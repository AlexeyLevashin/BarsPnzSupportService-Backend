using Domain.Enums;

namespace Domain.DbModels;

public class DbRequestStatusHistory
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid RequestId { get; set; }
    public Guid? ActorUserId { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
    public RequestStatus OldStatus { get; set; }
    public RequestStatus NewStatus { get; set; }
}
