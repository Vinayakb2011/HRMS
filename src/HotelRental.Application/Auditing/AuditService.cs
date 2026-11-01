using System.Text.Json;
using System.Text.Json.Serialization;
using HotelRental.Application.Abstractions;
using HotelRental.Domain.Auditing;

namespace HotelRental.Application.Auditing;

public sealed record AuditEvent(
    string EntityType,
    string? EntityId,
    string Action,
    string? Reason = null,
    object? NewValues = null,
    object? OldValues = null,
    Guid? UserId = null,
    string? UserName = null,
    Guid? SchedulerExecutionId = null);

public interface IAuditService
{
    /// <summary>Stages an audit record so it commits with the caller's next SaveChanges.</summary>
    void Add(AuditEvent auditEvent);

    Task WriteAsync(AuditEvent auditEvent, CancellationToken cancellationToken);
}

public static class AuditJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}

internal sealed class AuditService(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IAuditService
{
    private static JsonSerializerOptions JsonOptions => AuditJson.Options;

    public void Add(AuditEvent auditEvent)
    {
        db.AuditLogs.Add(new AuditLog
        {
            EntityType = auditEvent.EntityType,
            EntityId = auditEvent.EntityId,
            Action = auditEvent.Action,
            Reason = auditEvent.Reason,
            NewValuesJson = auditEvent.NewValues is null ? null : JsonSerializer.Serialize(auditEvent.NewValues, JsonOptions),
            OldValuesJson = auditEvent.OldValues is null ? null : JsonSerializer.Serialize(auditEvent.OldValues, JsonOptions),
            UserId = auditEvent.UserId ?? currentUser.UserId,
            UserName = auditEvent.UserName ?? currentUser.UserName,
            TimestampUtc = timeProvider.GetUtcNow(),
            IpAddress = currentUser.IpAddress,
            CorrelationId = currentUser.CorrelationId,
            Source = currentUser.Source,
            SchedulerExecutionId = auditEvent.SchedulerExecutionId ?? currentUser.SchedulerExecutionId,
        });
    }

    public async Task WriteAsync(AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        Add(auditEvent);
        await db.SaveChangesAsync(cancellationToken);
    }
}
