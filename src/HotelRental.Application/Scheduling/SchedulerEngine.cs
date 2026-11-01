using HotelRental.Application.Abstractions;
using HotelRental.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HotelRental.Application.Scheduling;

/// <summary>
/// Runs due jobs. Each due job is claimed with a conditional update so it runs once even with several workers.
/// A run missed while the machine was off executes once on the next tick and is flagged as late (recovery).
/// </summary>
public sealed class SchedulerEngine(IServiceScopeFactory scopeFactory, ILogger<SchedulerEngine> logger)
{
    private static readonly TimeSpan LateThreshold = TimeSpan.FromMinutes(10);

    public async Task<int> RunDueJobsAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        List<SchedulerConfiguration> due;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            foreach (var unscheduled in await db.SchedulerConfigurations.Where(c => c.IsEnabled && c.NextRunAt == null).ToListAsync(cancellationToken))
            {
                unscheduled.NextRunAt = unscheduled.ComputeNext(nowUtc);
            }

            await db.SaveChangesAsync(cancellationToken);
            due = await db.SchedulerConfigurations.AsNoTracking()
                .Where(c => c.IsEnabled && c.NextRunAt != null && c.NextRunAt <= nowUtc)
                .OrderBy(c => c.NextRunAt)
                .ToListAsync(cancellationToken);
        }

        var executed = 0;
        foreach (var configuration in due)
        {
            if (await TryClaimAsync(configuration, nowUtc, cancellationToken))
            {
                await ExecuteAsync(configuration, nowUtc, cancellationToken);
                executed++;
            }
        }

        return executed;
    }

    public async Task HeartbeatAsync(string instanceName, DateTimeOffset startedAt, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var heartbeat = await db.SchedulerHeartbeats.FirstOrDefaultAsync(h => h.InstanceName == instanceName, cancellationToken);
        if (heartbeat is null)
        {
            db.SchedulerHeartbeats.Add(new SchedulerHeartbeat
            {
                InstanceName = instanceName,
                MachineName = Environment.MachineName,
                StartedAt = startedAt,
                LastBeatAt = nowUtc,
                Version = typeof(SchedulerEngine).Assembly.GetName().Version?.ToString(),
            });
        }
        else
        {
            heartbeat.StartedAt = startedAt;
            heartbeat.LastBeatAt = nowUtc;
            heartbeat.MachineName = Environment.MachineName;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<bool> TryClaimAsync(SchedulerConfiguration configuration, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var expected = configuration.NextRunAt;
        var next = configuration.ComputeNext(nowUtc);
        var claimed = await db.SchedulerConfigurations
            .Where(c => c.Id == configuration.Id && c.NextRunAt == expected)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.NextRunAt, next).SetProperty(c => c.LastRunAt, nowUtc)
                .SetProperty(c => c.LastStatus, "Running"), cancellationToken);
        return claimed == 1;
    }

    private async Task ExecuteAsync(SchedulerConfiguration configuration, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var scheduledFor = configuration.NextRunAt;
        var context = new JobContext(configuration.JobName, nowUtc, scheduledFor, scheduledFor is { } at && nowUtc - at > LateThreshold, configuration);
        JobResult result;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            if (scope.ServiceProvider.GetService<ICurrentUser>() is SystemCurrentUser systemUser)
            {
                systemUser.Source = "Scheduler";
                systemUser.UserName = "scheduler";
            }

            var job = scope.ServiceProvider.GetServices<IScheduledJob>().FirstOrDefault(j => j.JobName == configuration.JobName);
            if (job is null)
            {
                result = new JobResult("Skipped", "No job implementation is registered.");
            }
            else
            {
                using var _ = logger.BeginScope(new Dictionary<string, object> { ["JobName"] = configuration.JobName });
                try
                {
                    if (context.IsLate)
                    {
                        logger.LogWarning("Job {JobName} was due at {DueAt:o} and is running late (recovery)", configuration.JobName, scheduledFor);
                    }

                    result = await job.ExecuteAsync(context, cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "Job {JobName} failed", configuration.JobName);
                    result = new JobResult("Failed", exception.Message);
                }
            }
        }

        await using var stateScope = scopeFactory.CreateAsyncScope();
        var db = stateScope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        await db.SchedulerConfigurations.Where(c => c.Id == configuration.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastStatus, result.Status)
                .SetProperty(c => c.LastMessage, result.Message == null ? null : result.Message.Length > 1000 ? result.Message.Substring(0, 1000) : result.Message),
                CancellationToken.None);
        logger.LogInformation("Job {JobName} finished with {Status}: {Message}", configuration.JobName, result.Status, result.Message);
    }
}
