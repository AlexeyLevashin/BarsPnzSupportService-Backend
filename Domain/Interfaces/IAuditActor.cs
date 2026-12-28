namespace Domain.Interfaces;

public interface IAuditActor
{
    Guid? UserId { get; }
}
