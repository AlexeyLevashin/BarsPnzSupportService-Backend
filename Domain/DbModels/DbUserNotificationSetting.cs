using Domain.Enums;

namespace Domain.DbModels;

// Строка существует только для отключённых уведомлений:
// нет строки - уведомление включено (значение по умолчанию).
public class DbUserNotificationSetting
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public NotificationType Type { get; set; }
    public DbUser User { get; set; }
}
