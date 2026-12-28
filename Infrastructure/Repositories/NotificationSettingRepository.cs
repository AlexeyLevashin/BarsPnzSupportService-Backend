using Domain.DbModels;
using Domain.Enums;
using Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Persistence;

namespace Infrastructure.Repositories;

public class NotificationSettingRepository : INotificationSettingRepository
{
    private readonly ApplicationContext _context;

    public NotificationSettingRepository(ApplicationContext context)
    {
        _context = context;
    }

    public async Task<bool> IsEnabledAsync(Guid userId, NotificationType type)
    {
        // Отсутствие строки = включено
        return !await _context.UserNotificationSettings
            .AnyAsync(s => s.UserId == userId && s.Type == type);
    }

    public Task<List<NotificationType>> GetDisabledAsync(Guid userId)
    {
        return _context.UserNotificationSettings
            .Where(s => s.UserId == userId)
            .Select(s => s.Type)
            .ToListAsync();
    }

    public async Task SetAsync(Guid userId, NotificationType type, bool isEnabled)
    {
        if (isEnabled)
        {
            // Отсутствие строки = включено
            await _context.UserNotificationSettings
                .Where(s => s.UserId == userId && s.Type == type)
                .ExecuteDeleteAsync();
            return;
        }

        var exists = await _context.UserNotificationSettings
            .AnyAsync(s => s.UserId == userId && s.Type == type);
        if (exists)
        {
            return;
        }

        _context.UserNotificationSettings.Add(new DbUserNotificationSetting
        {
            UserId = userId,
            Type = type
        });
        await _context.SaveChangesAsync();
    }
}
