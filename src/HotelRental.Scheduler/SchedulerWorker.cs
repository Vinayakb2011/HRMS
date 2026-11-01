using HotelRental.Application.Scheduling;
using HotelRental.Domain.Scheduling;
using HotelRental.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Scheduler;

/// <summary>Polls the database for due jobs; schedules live in scheduler_configurations, so restarts lose nothing.</summary>
internal sealed class SchedulerWorker(
    SchedulerEngine engine,
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    TimeProvider timeProvider,
    ILogger<SchedulerWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(configuration.GetValue("Scheduler:PollSeconds", 30));
        var instanceName = configuration["Scheduler:InstanceName"] ?? $"{Environment.MachineName}-scheduler";
        var startedAt = timeProvider.GetUtcNow();
        logger.LogInformation("Scheduler worker {Instance} starting; polling every {Interval}", instanceName, interval);

        await WaitForDatabaseAsync(stoppingToken);
        await QueueStartupRecoveryAsync(stoppingToken);

        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                var now = timeProvider.GetUtcNow();
                await engine.HeartbeatAsync(instanceName, startedAt, now, stoppingToken);
                var executed = await engine.RunDueJobsAsync(now, stoppingToken);
                if (executed > 0)
                {
                    logger.LogDebug("{Count} job(s) executed", executed);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Scheduler tick failed; retrying on the next tick");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Scheduler worker stopping");
        await base.StopAsync(cancellationToken);
    }

    private async Task WaitForDatabaseAsync(CancellationToken stoppingToken)
    {
        var delay = TimeSpan.FromSeconds(5);
        while (!stoppingToken.IsCancellationRequested)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HotelRentalDbContext>();
            try
            {
                if (await db.Database.CanConnectAsync(stoppingToken) &&
                    !(await db.Database.GetPendingMigrationsAsync(stoppingToken)).Any())
                {
                    return;
                }

                logger.LogWarning("Database is not ready (unreachable or migrations pending); retrying in {Delay}", delay);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Database check failed; retrying in {Delay}", delay);
            }

            await Task.Delay(delay, stoppingToken);
            delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 300));
        }
    }

    private async Task QueueStartupRecoveryAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HotelRentalDbContext>();
        var now = timeProvider.GetUtcNow();
        var queued = await db.SchedulerConfigurations
            .Where(c => c.JobName == JobNames.SchedulerRecovery && c.IsEnabled)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.NextRunAt, now), stoppingToken);
        if (queued > 0)
        {
            logger.LogInformation("Startup recovery check queued");
        }
    }
}
