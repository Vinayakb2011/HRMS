using System.Reflection;
using System.Text.Json;
using HotelRental.Application.Abstractions;
using HotelRental.Application.Auditing;
using HotelRental.Domain.Auditing;
using HotelRental.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HotelRental.Infrastructure.Persistence.Interceptors;

internal sealed class AuditSaveChangesInterceptor(ICurrentUser currentUser, TimeProvider timeProvider) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Apply(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Apply(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Apply(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        context.ChangeTracker.DetectChanges();
        var now = timeProvider.GetUtcNow();
        var userName = currentUser.UserName ?? currentUser.Source;
        var auditLogs = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries<IAuditableEntity>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                     .ToList())
        {
            if (entry.State == EntityState.Deleted && entry.Entity is ISoftDeletable)
            {
                // Financial and master records are never hard-deleted.
                entry.State = EntityState.Modified;
                entry.Property(nameof(ISoftDeletable.IsDeleted)).CurrentValue = true;
                entry.Property(nameof(ISoftDeletable.DeletedAt)).CurrentValue = now;
                entry.Property(nameof(ISoftDeletable.DeletedBy)).CurrentValue = userName;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Property(nameof(IAuditableEntity.CreatedAt)).CurrentValue = now;
                    entry.Property(nameof(IAuditableEntity.CreatedBy)).CurrentValue = userName;
                    break;
                case EntityState.Modified:
                    entry.Property(nameof(IAuditableEntity.CreatedAt)).IsModified = false;
                    entry.Property(nameof(IAuditableEntity.CreatedBy)).IsModified = false;
                    entry.Property(nameof(IAuditableEntity.UpdatedAt)).CurrentValue = now;
                    entry.Property(nameof(IAuditableEntity.UpdatedBy)).CurrentValue = userName;
                    break;
            }

            if (CreateAuditLog(entry, now) is { } auditLog)
            {
                auditLogs.Add(auditLog);
            }
        }

        context.Set<AuditLog>().AddRange(auditLogs);
    }

    private AuditLog? CreateAuditLog(EntityEntry<IAuditableEntity> entry, DateTimeOffset now)
    {
        var oldValues = new Dictionary<string, object?>();
        var newValues = new Dictionary<string, object?>();
        var changedFields = new List<string>();

        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name;
            if (name is nameof(AuditableEntity.RowVersion) or nameof(IAuditableEntity.UpdatedAt) or nameof(IAuditableEntity.UpdatedBy))
            {
                continue;
            }

            var sensitive = property.Metadata.PropertyInfo?.GetCustomAttribute<SensitiveDataAttribute>();
            object? Mask(object? value) => sensitive is null ? value : Masking.Mask(value?.ToString(), sensitive.VisibleTrailingCharacters);

            switch (entry.State)
            {
                case EntityState.Added:
                    newValues[name] = Mask(property.CurrentValue);
                    break;
                case EntityState.Deleted:
                    oldValues[name] = Mask(property.OriginalValue);
                    break;
                case EntityState.Modified when property.IsModified && !Equals(property.OriginalValue, property.CurrentValue):
                    oldValues[name] = Mask(property.OriginalValue);
                    newValues[name] = Mask(property.CurrentValue);
                    changedFields.Add(name);
                    break;
            }
        }

        if (entry.State == EntityState.Modified && changedFields.Count == 0)
        {
            return null;
        }

        return new AuditLog
        {
            EntityType = entry.Metadata.ClrType.Name,
            EntityId = entry.Entity.Id.ToString(),
            Action = ResolveAction(entry.State, changedFields, newValues),
            OldValuesJson = oldValues.Count == 0 ? null : JsonSerializer.Serialize(oldValues, AuditJson.Options),
            NewValuesJson = newValues.Count == 0 ? null : JsonSerializer.Serialize(newValues, AuditJson.Options),
            ChangedFieldsJson = changedFields.Count == 0 ? null : JsonSerializer.Serialize(changedFields, AuditJson.Options),
            UserId = currentUser.UserId,
            UserName = currentUser.UserName,
            TimestampUtc = now,
            IpAddress = currentUser.IpAddress,
            CorrelationId = currentUser.CorrelationId,
            Source = currentUser.Source,
            SchedulerExecutionId = currentUser.SchedulerExecutionId,
        };
    }

    private static string ResolveAction(EntityState state, List<string> changedFields, Dictionary<string, object?> newValues)
    {
        if (state == EntityState.Added)
        {
            return AuditActions.Create;
        }

        if (state == EntityState.Deleted)
        {
            return "Delete";
        }

        if (changedFields.Contains(nameof(ISoftDeletable.IsDeleted)) && newValues[nameof(ISoftDeletable.IsDeleted)] is true)
        {
            return AuditActions.LogicalDelete;
        }

        if (changedFields is [nameof(IActivatable.IsActive)])
        {
            return newValues[nameof(IActivatable.IsActive)] is true ? AuditActions.Enable : AuditActions.Disable;
        }

        return AuditActions.Update;
    }
}
