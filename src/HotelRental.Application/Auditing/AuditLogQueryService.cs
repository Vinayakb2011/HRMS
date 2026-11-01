using HotelRental.Application.Abstractions;
using HotelRental.Application.Common;
using HotelRental.Contracts.Audit;
using HotelRental.Contracts.Common;
using HotelRental.Domain.Auditing;
using HotelRental.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Auditing;

public interface IAuditLogQueryService
{
    Task<PagedResult<AuditLogResponse>> SearchAsync(AuditLogQuery query, CancellationToken cancellationToken);
    Task<AuditLogResponse> GetAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed class AuditLogQueryService(IApplicationDbContext db) : IAuditLogQueryService
{
    public Task<PagedResult<AuditLogResponse>> SearchAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        var logs = db.AuditLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.UserName))
        {
            var userName = query.UserName.Trim().ToLower();
            logs = logs.Where(log => log.UserName != null && log.UserName.ToLower().Contains(userName));
        }

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            logs = logs.Where(log => log.EntityType == query.EntityType);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityId))
        {
            logs = logs.Where(log => log.EntityId == query.EntityId);
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            logs = logs.Where(log => log.Action == query.Action);
        }

        if (query.FromUtc is { } from)
        {
            logs = logs.Where(log => log.TimestampUtc >= from);
        }

        if (query.ToUtc is { } to)
        {
            logs = logs.Where(log => log.TimestampUtc <= to);
        }

        logs = query.Descending || string.IsNullOrEmpty(query.SortDirection)
            ? logs.OrderByDescending(log => log.TimestampUtc)
            : logs.OrderBy(log => log.TimestampUtc);

        return logs.Select(ToResponse).ToPagedResultAsync(query, cancellationToken);
    }

    public async Task<AuditLogResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.AuditLogs.AsNoTracking().Where(log => log.Id == id).Select(ToResponse).FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Audit log", id);

    private static readonly System.Linq.Expressions.Expression<Func<AuditLog, AuditLogResponse>> ToResponse = log =>
        new AuditLogResponse(
            log.Id, log.EntityType, log.EntityId, log.Action, log.OldValuesJson, log.NewValuesJson, log.ChangedFieldsJson,
            log.UserId, log.UserName, log.TimestampUtc, log.IpAddress, log.CorrelationId, log.Reason, log.Source,
            log.SchedulerExecutionId);
}
