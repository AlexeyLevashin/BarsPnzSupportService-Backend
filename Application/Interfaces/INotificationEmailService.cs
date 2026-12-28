using Application.Dto.EmailMessages.Requests;
using Domain.Enums;

namespace Application.Interfaces;

// Обёртка над IEmailService для отключаемых уведомлений:
// перед постановкой в очередь проверяет настройку ПОЛУЧАТЕЛЯ.
// Служебные письма (коды, пароли) отправляются через IEmailService напрямую.
public interface INotificationEmailService
{
    public Task SendIfEnabledAsync(Guid userId, NotificationType type, EmailMessageRequest email);
}
