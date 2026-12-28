using Application.Dto.EmailMessages.Requests;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Enums;
using Domain.Interfaces;
using Hangfire;

namespace Application.Services;

public class NotificationEmailService : INotificationEmailService
{
    private readonly INotificationSettingRepository _notificationSettings;
    private readonly IBackgroundJobClient _backgroundJobClient;

    public NotificationEmailService(INotificationSettingRepository notificationSettings, IBackgroundJobClient backgroundJobClient)
    {
        _notificationSettings = notificationSettings;
        _backgroundJobClient = backgroundJobClient;
    }

    public async Task SendIfEnabledAsync(Guid userId, NotificationType type, EmailMessageRequest email)
    {
        if (!await _notificationSettings.IsEnabledAsync(userId, type))
        {
            return;
        }

        _backgroundJobClient.Enqueue<IEmailService>(x => x.SendEmailAsync(email));
    }
}
