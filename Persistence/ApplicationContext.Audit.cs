using Domain.DbModels;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Persistence;

// АУДИТ ИЗМЕНЕНИЙ (работает сам, без вызовов из сервисов!)
//
// Здесь переопределён SaveChanges: перед сохранением EF просматривает ChangeTracker
// (список всех загруженных и изменённых сущностей) и по реальным изменениям
// автоматически добавляет записи в три таблицы:
//
//   MessageAuditLogs    - кто и когда отредактировал сообщение (текст/тип, вложения);
//   RequestAuditLogs    - кто и когда изменил заявку (поля, состав операторов);
//   RequestStatusHistory- переходы статусов заявки (было -> стало).
//
// Поэтому в MessageService/RequestService и т.д. НЕ нужно ничего логировать вручную:
// любое изменение, сохранённое через SaveChanges/SaveChangesAsync, попадает в аудит.
// Кто исполнитель - определяет IAuditActor (HttpAuditActor берёт его из JWT текущего
// запроса; в фоновых задачах без HTTP - null, т.е. "система").
//
// Важно: ExecuteUpdate/ExecuteDelete и сырой SQL обходят ChangeTracker - через них
// аудируемые сущности редактировать нельзя (аудит такой обход не увидит).
// Правила, что именно считается редактированием, - в AddAuditEntries ниже.
public partial class ApplicationContext
{
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        var auditEntries = AddAuditEntries();
        try
        {
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
        catch
        {
            DetachAuditEntries(auditEntries);
            throw;
        }
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        var auditEntries = AddAuditEntries();
        try
        {
            // Изменения и аудит входят в один SaveChanges и одну транзакцию EF.
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch
        {
            DetachAuditEntries(auditEntries);
            throw;
        }
    }

    private List<object> AddAuditEntries()
    {
        ChangeTracker.DetectChanges();
        var entries = ChangeTracker.Entries().ToList();
        var now = DateTime.UtcNow;
        var actorUserId = _auditActor?.UserId;
        var auditEntries = new List<object>();
        var messageIds = new HashSet<Guid>();
        var requestIds = new HashSet<Guid>();
        var newMessageIds = entries.Where(e => e.Entity is DbMessage && e.State == EntityState.Added)
            .Select(e => ((DbMessage)e.Entity).Id).ToHashSet();
        var deletedMessageIds = entries.Where(e => e.Entity is DbMessage && e.State == EntityState.Deleted)
            .Select(e => ((DbMessage)e.Entity).Id).ToHashSet();
        var newRequestIds = entries.Where(e => e.Entity is DbRequest && e.State == EntityState.Added)
            .Select(e => ((DbRequest)e.Entity).Id).ToHashSet();
        var deletedRequestIds = entries.Where(e => e.Entity is DbRequest && e.State == EntityState.Deleted)
            .Select(e => ((DbRequest)e.Entity).Id).ToHashSet();

        foreach (var entry in entries.Where(e => e.State == EntityState.Modified))
        {
            var changedProperties = entry.Properties
                .Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue)).ToList();

            if (entry.Entity is DbMessage message && changedProperties.Any(p =>
                    p.Metadata.Name is nameof(DbMessage.Text) or nameof(DbMessage.Type)))
            {
                messageIds.Add(message.Id);
            }

            if (entry.Entity is DbRequest request)
            {
                var status = changedProperties.FirstOrDefault(p => p.Metadata.Name == nameof(DbRequest.Status));
                if (status is not null)
                {
                    auditEntries.Add(new DbRequestStatusHistory
                    {
                        RequestId = request.Id,
                        ActorUserId = actorUserId,
                        OccurredAt = now,
                        OldStatus = (RequestStatus)status.OriginalValue!,
                        NewStatus = (RequestStatus)status.CurrentValue!
                    });
                }

                // ClosedAt сопровождает статус и не является отдельным редактированием.
                if (changedProperties.Any(p => p.Metadata.Name is not
                        (nameof(DbRequest.Status) or nameof(DbRequest.ClosedAt))))
                {
                    requestIds.Add(request.Id);
                }
            }
        }

        // Прикрепление/удаление вложений тоже считается редактированием сообщения.
        foreach (var entry in entries.Where(e => e.Entity is DbAttachment &&
                     e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var property = entry.Property(nameof(DbAttachment.MessageId));
            if (entry.State == EntityState.Modified && Equals(property.OriginalValue, property.CurrentValue))
                continue;

            if (entry.State != EntityState.Added && property.OriginalValue is Guid oldMessageId)
                messageIds.Add(oldMessageId);
            if (entry.State != EntityState.Deleted && property.CurrentValue is Guid newMessageId)
                messageIds.Add(newMessageId);
        }

        // Изменения исполнителей представлены EF отдельными строками связи many-to-many.
        var operators = Model.FindEntityType(typeof(DbRequest))!
            .FindSkipNavigation(nameof(DbRequest.Operators))!;
        var requestIdProperty = operators.ForeignKey.Properties.Single().Name;
        foreach (var entry in entries.Where(e => e.Metadata == operators.JoinEntityType &&
                     e.State is EntityState.Added or EntityState.Deleted))
        {
            requestIds.Add((Guid)entry.Property(requestIdProperty).CurrentValue!);
        }

        auditEntries.AddRange(messageIds.Except(newMessageIds).Except(deletedMessageIds).Select(id => new DbMessageAuditLog
        {
            MessageId = id, ActorUserId = actorUserId, OccurredAt = now
        }));
        auditEntries.AddRange(requestIds.Except(newRequestIds).Except(deletedRequestIds).Select(id => new DbRequestAuditLog
        {
            RequestId = id, ActorUserId = actorUserId, OccurredAt = now
        }));
        AddRange(auditEntries);
        return auditEntries;
    }

    private void DetachAuditEntries(IEnumerable<object> auditEntries)
    {
        // Повтор SaveChanges после ошибки не должен создавать дубликаты аудита.
        foreach (var entry in auditEntries)
            Entry(entry).State = EntityState.Detached;
    }
}
