using HotelRental.Contracts.Common;

namespace HotelRental.Contracts.Audit;

public sealed record AuditLogResponse(
    Guid Id,
    string EntityType,
    string? EntityId,
    string Action,
    string? OldValuesJson,
    string? NewValuesJson,
    string? ChangedFieldsJson,
    Guid? UserId,
    string? UserName,
    DateTimeOffset TimestampUtc,
    string? IpAddress,
    string? CorrelationId,
    string? Reason,
    string Source,
    Guid? SchedulerExecutionId);

public sealed class AuditLogQuery : PageQuery
{
    public string? UserName { get; set; }
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? Action { get; set; }
    public DateTimeOffset? FromUtc { get; set; }
    public DateTimeOffset? ToUtc { get; set; }
}
