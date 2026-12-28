using Domain.Enums;

namespace Domain.Interfaces;

public interface INotificationSettingRepository
{
    // Отсутствие строки = включено, поэтому "включено" хранится неявно
    public Task<bool> IsEnabledAsync(Guid userId, NotificationType type);
    public Task<List<NotificationType>> GetDisabledAsync(Guid userId);

    // Полностью владеет сохранением: isEnabled = true удаляет строку, false - создаёт
    public Task SetAsync(Guid userId, NotificationType type, bool isEnabled);
}
