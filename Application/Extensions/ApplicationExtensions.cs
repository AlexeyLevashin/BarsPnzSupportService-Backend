using System.Reflection;
using Application.Authentication;
using Application.Common.Minio;
using Application.Common.Validators;
using Application.Common.Validators.Interfaces;
using Application.EmailTemplates;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Application.Services;
using Mapster;
using MapsterMapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Application.Extensions;

public static class ApplicationExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IInstitutionService, InstitutionService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddScoped<INotificationEmailService, NotificationEmailService>();
        services.AddScoped<ITwoFactorService, TwoFactorAuthService>();
        services.AddScoped<IRequestService, RequestService>();
        services.AddScoped<IMessageService, MessageService>();
        services.AddScoped<IAttachmentService, AttachmentService>();
        services.AddScoped<IAutoCloseStaleRequestsJob, AutoCloseStaleRequestsJob>();
        services.AddScoped<IEmployeeService, EmployeeService>();
        services.AddScoped<IJobTitleService, JobTitleService>();
        services.AddScoped<IWorkplaceValidationService, WorkplaceValidationService>();
        services.AddScoped<IEmailTemplateBuilder, EmailTemplateBuilder>();
        services.AddScoped<IInboundEmailService, InboundEmailService>();
        services.Configure<TwoFactorOptions>(configuration.GetSection("TwoFactor"));
        services.AddOptions<LoginOptions>()
            .Bind(configuration.GetSection("Login"))
            .Validate(options => options.MaxFailedAttempts > 0, "Login:MaxFailedAttempts must be greater than zero.")
            .Validate(options => options.LockoutMinutes > 0, "Login:LockoutMinutes must be greater than zero.")
            .ValidateOnStart();
        services.Configure<FileUploadOptions>(configuration.GetSection("FileUpload"));
        var config = TypeAdapterConfig.GlobalSettings;
        config.Scan(Assembly.GetExecutingAssembly()); 
        
        return services;
    }
}
