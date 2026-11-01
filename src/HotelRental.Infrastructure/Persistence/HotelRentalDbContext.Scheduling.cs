using HotelRental.Application.Scheduling;
using HotelRental.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HotelRental.Infrastructure.Persistence;

public sealed partial class HotelRentalDbContext
{
    public DbSet<SchedulerConfiguration> SchedulerConfigurations => Set<SchedulerConfiguration>();
    public DbSet<SchedulerHeartbeat> SchedulerHeartbeats => Set<SchedulerHeartbeat>();
}

/// <summary>Degraded (not unhealthy) when the scheduler worker stops sending heartbeats, so the API stays available.</summary>
internal sealed class SchedulerHealthCheck(HotelRentalDbContext db, TimeProvider timeProvider) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var lastBeat = await db.SchedulerHeartbeats.AsNoTracking().MaxAsync(h => (DateTimeOffset?)h.LastBeatAt, cancellationToken);
        if (lastBeat is null)
        {
            return HealthCheckResult.Degraded("The scheduler worker has never reported a heartbeat.");
        }

        var age = timeProvider.GetUtcNow() - lastBeat.Value;
        return age <= SchedulerDefaults.HeartbeatTimeout
            ? HealthCheckResult.Healthy(data: new Dictionary<string, object> { ["lastHeartbeat"] = lastBeat.Value })
            : HealthCheckResult.Degraded($"The scheduler worker last reported {age.TotalMinutes:0} minutes ago.");
    }
}
