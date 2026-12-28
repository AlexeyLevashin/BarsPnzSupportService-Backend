using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Application.Authentication;
using Application.Dto.Authorization.Requests;
using Application.Dto.Authorization.Responses;
using Application.Exceptions.Auth;
using Application.Exceptions.Institutions;
using Application.Exceptions.Requests;
using Application.Exceptions.Users;
using Application.Interfaces;
using Application.Interfaces.Authentication;
using Application.Interfaces.Repositories;
using Domain.DbModels;
using Domain.Enums;
using Domain.Interfaces;
using Mapster;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace Application.Services;

public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IInstitutionRepository _institutionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordService _passwordService;
    private readonly IJwtProvider _jwtProvider;
    private readonly ITwoFactorService _twoFactorService;
    private readonly LoginOptions _loginOptions;

    public AuthService(IUserRepository userRepository, IInstitutionRepository institutionRepository, IUnitOfWork unitOfWork, IPasswordService passwordService, IJwtProvider jwtProvider, ITwoFactorService twoFactorService, IOptions<LoginOptions> loginOptions)
    {
        _userRepository = userRepository;
        _institutionRepository = institutionRepository;
        _unitOfWork = unitOfWork;
        _passwordService = passwordService;
        _jwtProvider = jwtProvider;
        _twoFactorService = twoFactorService;
        _loginOptions = loginOptions.Value;
    }

    public async Task<LoginSuccessResponse> LoginAsync(LoginRequest request)
    {
        var user = await _userRepository.GetByEmailAsync(request.Email);

        if (user is null || !user.IsActivated)
        {
            throw new FailureAuthorizationException();
        }

        // Бюджет попыток исчерпан: пока окно не истекло - отказ,
        // после истечения возвращается ОДНА попытка
        if (user.LoginFailedAttempts >= _loginOptions.MaxFailedAttempts)
        {
            if (user.LoginLockedUntil is { } lockedUntil && lockedUntil > DateTime.UtcNow)
            {
                throw new FailureAuthorizationException();
            }

            user.LoginFailedAttempts = _loginOptions.MaxFailedAttempts - 1;
            user.LoginLockedUntil = null;
            await _unitOfWork.SaveChangesAsync();
        }

        if (!_passwordService.Verify(request.Password, user.PasswordHash))
        {
            user.LoginFailedAttempts++;

            if (user.LoginFailedAttempts >= _loginOptions.MaxFailedAttempts)
            {
                user.LoginLockedUntil = DateTime.UtcNow.AddMinutes(_loginOptions.LockoutMinutes);
            }

            await _unitOfWork.SaveChangesAsync();

            throw new FailureAuthorizationException();
        }

        user.LoginFailedAttempts = 0;
        user.LoginLockedUntil = null;
        await _unitOfWork.SaveChangesAsync();

        if (await _twoFactorService.IsEnabledAsync(user.Id))
        {
            // Пароль верен, но второму фактору нужен код: полный доступ не выдаётся
            return new LoginSuccessResponse
            {
                RequiresTwoFactor = true,
                TwoFactorToken = _jwtProvider.GenerateTwoFactorToken(user)
            };
        }

        var accessToken = _jwtProvider.GenerateAccessToken(user);
        var refreshToken = _jwtProvider.GenerateRefreshToken(user);
        
        return new LoginSuccessResponse
        {
            AccessToken = accessToken, RefreshToken = refreshToken
        };
    }

    public async Task<LoginSuccessResponse> RegisterAsync(RegisterRequest request)
    {
        if (await _userRepository.IsEmailTakenAsync(request.Email))
        {
            throw new UserWithEmailIsAlreadyExistException();
        }

        if (request.InstitutionId is null)
        {
            throw new NoInstitutionSelected();
        }

        var institution = await _institutionRepository.GetByIdAsync(request.InstitutionId.Value);
        if (institution is null)
        {
            throw new InstitutionNotFoundException();
        }

        var employee = new DbEmployee
        {
            Name = request.Name,
            Surname = request.Surname,
            Patronymic = request.Patronymic,
            Email = request.Email,
            IsUser = true,
            EmployeeInstitutions = new List<DbEmployeeInstitution>
            {
                new() { InstitutionId = request.InstitutionId.Value }
            }
        };
        var newUser = new DbUser
        {
            Email = request.Email,
            PasswordHash = _passwordService.Hash(request.Password),
            Role = UserRole.User,
            IsActivated = true,
            Employee = employee
        };
        await _userRepository.AddAsync(newUser);
        await _unitOfWork.SaveChangesAsync();

        var accessToken = _jwtProvider.GenerateAccessToken(newUser);
        var refreshToken = _jwtProvider.GenerateRefreshToken(newUser);
        
        return new LoginSuccessResponse
        {
            AccessToken = accessToken, RefreshToken = refreshToken
        };
    }

    public async Task<LoginSuccessResponse> RefreshTokenAsync(RefreshRequest request)
    {
        var principal = _jwtProvider.ValidateToken(request.RefreshToken);
        if (principal is null)
        {
            throw new InvalidTokenException();
        }

        var userIdString = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdString) || !Guid.TryParse(userIdString, out Guid userId))
        {
            throw new InvalidUserIdInTokenException();
        }

        var user = await _userRepository.GetByIdAsync(userId);
        if (user is null || !user.IsActivated)
        {
            throw new UserNotFoundException();
        }

        var newAccessToken = _jwtProvider.GenerateAccessToken(user);
        var newRefreshToken = _jwtProvider.GenerateRefreshToken(user);

        return new LoginSuccessResponse
        {
            AccessToken = newAccessToken,
            RefreshToken = newRefreshToken
        };
    }
}
