using HotelRental.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace HotelRental.Application.Abstractions;

public interface ICurrentUser
{
    Guid? UserId { get; }
    string? UserName { get; }
    string? IpAddress { get; }
    string? CorrelationId { get; }
    string Source { get; }
    Guid? SchedulerExecutionId { get; }
    bool IsInRole(string role);
}

public partial interface IApplicationDbContext
{
    DbSet<AuditLog> AuditLogs { get; }

    DatabaseFacade Database { get; }

    ChangeTracker ChangeTracker { get; }

    EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IDatabaseErrors
{
    bool IsUniqueViolation(Exception exception);
}
