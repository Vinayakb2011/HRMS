using FluentValidation;
using HotelRental.Application.Abstractions;
using HotelRental.Application.Auditing;
using HotelRental.Application.Common;
using HotelRental.Application.Hotels;
using HotelRental.Contracts.Scheduler;
using HotelRental.Domain.Auditing;
using HotelRental.Domain.Common;
using HotelRental.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Scheduling;

public sealed class SchedulerConfigurationRequestValidator : AbstractValidator<SchedulerConfigurationRequest>
{
    public SchedulerConfigurationRequestValidator()
    {
        RuleFor(x => x.ScheduleType).IsEnumName(typeof(ScheduleType), caseSensitive: false);
        RuleFor(x => x.DayOfMonth).NotNull().InclusiveBetween(1, 31).When(x => x.ScheduleType == nameof(ScheduleType.Monthly));
        RuleFor(x => x.TimeOfDay).NotNull().When(x => x.ScheduleType != nameof(ScheduleType.Interval));
        RuleFor(x => x.IntervalMinutes).NotNull().InclusiveBetween(1, 1440).When(x => x.ScheduleType == nameof(ScheduleType.Interval));
        RuleFor(x => x.TimeZoneId).ValidTimeZone();
    }
}

public interface ISchedulerService
{
    Task<IReadOnlyList<SchedulerConfigurationResponse>> ListAsync(CancellationToken cancellationToken);
    Task<SchedulerConfigurationResponse> UpdateAsync(string jobName, SchedulerConfigurationRequest request, CancellationToken cancellationToken);
    Task<SchedulerConfigurationResponse> TriggerAsync(string jobName, CancellationToken cancellationToken);
    Task<SchedulerStatusResponse> GetStatusAsync(CancellationToken cancellationToken);
}

public static class SchedulerDefaults
{
    public static readonly TimeSpan HeartbeatTimeout = TimeSpan.FromMinutes(3);
}

internal sealed class SchedulerService(IApplicationDbContext db, IAuditService auditService, ICurrentUser currentUser, TimeProvider timeProvider)
    : ISchedulerService
{
    private static readonly TimeSpan HeartbeatTimeout = SchedulerDefaults.HeartbeatTimeout;

    public async Task<IReadOnlyList<SchedulerConfigurationResponse>> ListAsync(CancellationToken cancellationToken) =>
        (await db.SchedulerConfigurations.AsNoTracking().OrderBy(c => c.DisplayName).ToListAsync(cancellationToken)).Select(ToResponse).ToList();

    public async Task<SchedulerConfigurationResponse> UpdateAsync(string jobName, SchedulerConfigurationRequest request, CancellationToken cancellationToken)
    {
        var configuration = await FindAsync(jobName, cancellationToken);
        var before = ToResponse(configuration);
        configuration.ScheduleType = Enum.Parse<ScheduleType>(request.ScheduleType, true);
        configuration.DayOfMonth = configuration.ScheduleType == ScheduleType.Monthly ? request.DayOfMonth : null;
        configuration.TimeOfDay = configuration.ScheduleType == ScheduleType.Interval ? null : request.TimeOfDay;
        configuration.IntervalMinutes = configuration.ScheduleType == ScheduleType.Interval ? request.IntervalMinutes : null;
        configuration.TimeZoneId = request.TimeZoneId;
        configuration.IsEnabled = request.IsEnabled;
        configuration.NextRunAt = request.IsEnabled ? configuration.ComputeNext(timeProvider.GetUtcNow()) : null;
        configuration.UpdatedAt = timeProvider.GetUtcNow();
        configuration.UpdatedBy = currentUser.UserName;
        auditService.Add(new AuditEvent(nameof(SchedulerConfiguration), jobName, AuditActions.ConfigurationChange,
            OldValues: before, NewValues: ToResponse(configuration)));
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(configuration);
    }

    public async Task<SchedulerConfigurationResponse> TriggerAsync(string jobName, CancellationToken cancellationToken)
    {
        if (jobName == JobNames.MonthlyInvoiceGeneration)
        {
            throw new BusinessRuleException("Use the Run Monthly Billing operation to bill a selected month.");
        }

        var configuration = await FindAsync(jobName, cancellationToken);
        if (!configuration.IsEnabled)
        {
            throw new BusinessRuleException("Enable the job before running it.");
        }

        configuration.NextRunAt = timeProvider.GetUtcNow();
        auditService.Add(new AuditEvent(nameof(SchedulerConfiguration), jobName, AuditActions.ManualSchedulerExecution, Reason: "Run now requested"));
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(configuration);
    }

    public async Task<SchedulerStatusResponse> GetStatusAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var heartbeat = await db.SchedulerHeartbeats.AsNoTracking().OrderByDescending(h => h.LastBeatAt).FirstOrDefaultAsync(cancellationToken);
        var monthly = await db.SchedulerConfigurations.AsNoTracking().FirstOrDefaultAsync(c => c.JobName == JobNames.MonthlyInvoiceGeneration, cancellationToken);
        var warnings = new List<string>();
        var online = heartbeat is not null && now - heartbeat.LastBeatAt <= HeartbeatTimeout;
        if (!online)
        {
            warnings.Add(heartbeat is null
                ? "The scheduler worker has never started. Automatic billing and emails will not run."
                : $"The scheduler worker has not reported since {heartbeat.LastBeatAt:u}. Automatic billing and emails are paused.");
        }

        string? billingStatus = null;
        Guid? executionId = null;
        if (monthly is { IsEnabled: true } && monthly.PreviousOccurrence(now) is { } dueAt)
        {
            var local = TimeZoneInfo.ConvertTime(dueAt, HotelClock.Find(monthly.TimeZoneId));
            var execution = await db.SchedulerExecutions.AsNoTracking()
                .Where(e => e.JobName == JobNames.MonthlyInvoiceGeneration && e.BillingYear == local.Year && e.BillingMonth == local.Month &&
                            e.HotelId == null)
                .OrderByDescending(e => e.ActualStartTime)
                .FirstOrDefaultAsync(cancellationToken);
            billingStatus = execution?.Status.ToString() ?? "NotRun";
            executionId = execution?.Id;
            if (execution is null)
            {
                warnings.Add($"Monthly billing for {local:MMMM yyyy} was due {dueAt:u} but has not run. It will run when the worker next starts, or run it manually.");
            }
            else if (execution.TriggeredBy == TriggerSource.Recovery)
            {
                warnings.Add($"Billing for {local:MMMM yyyy} ran late through recovery at {execution.ActualStartTime:u}.");
            }
            else if (execution.Status is ExecutionStatus.PartiallyCompleted or ExecutionStatus.Failed)
            {
                warnings.Add($"Billing for {local:MMMM yyyy} finished with status {execution.Status}. Review the execution.");
            }
        }
        else if (monthly is { IsEnabled: false })
        {
            warnings.Add("Automatic monthly billing is disabled.");
        }

        return new SchedulerStatusResponse
        {
            WorkerOnline = online,
            LastHeartbeatAt = heartbeat?.LastBeatAt,
            WorkerMachine = heartbeat?.MachineName,
            NextMonthlyRunAt = monthly?.NextRunAt ?? (monthly is { IsEnabled: true } ? monthly.ComputeNext(now) : null),
            CurrentMonthBillingStatus = billingStatus,
            CurrentMonthExecutionId = executionId,
            Warnings = warnings,
        };
    }

    private async Task<SchedulerConfiguration> FindAsync(string jobName, CancellationToken cancellationToken) =>
        await db.SchedulerConfigurations.FirstOrDefaultAsync(c => c.JobName == jobName, cancellationToken)
        ?? throw new NotFoundException("Scheduled job", jobName);

    private static SchedulerConfigurationResponse ToResponse(SchedulerConfiguration c) =>
        new(c.Id, c.JobName, c.DisplayName, c.Description, c.ScheduleType.ToString(), c.DayOfMonth, c.TimeOfDay, c.IntervalMinutes,
            c.TimeZoneId, c.IsEnabled, c.LastRunAt, c.NextRunAt, c.LastStatus, c.LastMessage, c.UpdatedAt, c.UpdatedBy);
}
