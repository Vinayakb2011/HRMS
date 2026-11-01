using HotelRental.Domain.Common;

namespace HotelRental.Domain.Scheduling;

public enum ScheduleType
{
    /// <summary>On DayOfMonth (clamped to the month's length) at TimeOfDay.</summary>
    Monthly,

    LastDayOfMonth,
    Daily,
    Interval,
}

/// <summary>Job schedule and runtime state. Not audited automatically; configuration changes are audited explicitly.</summary>
public sealed class SchedulerConfiguration : Entity
{
    public required string JobName { get; set; }
    public required string DisplayName { get; set; }
    public string? Description { get; set; }
    public ScheduleType ScheduleType { get; set; }
    public int? DayOfMonth { get; set; }
    public TimeOnly? TimeOfDay { get; set; }
    public int? IntervalMinutes { get; set; }
    public string TimeZoneId { get; set; } = "Asia/Kolkata";
    public bool IsEnabled { get; set; } = true;
    public DateTimeOffset? LastRunAt { get; set; }
    public DateTimeOffset? NextRunAt { get; set; }
    public string? LastStatus { get; set; }
    public string? LastMessage { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    /// <summary>Next occurrence strictly after <paramref name="afterUtc"/>, evaluated in the configured time zone.</summary>
    public DateTimeOffset ComputeNext(DateTimeOffset afterUtc)
    {
        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(TimeZoneId, out var found) ? found : TimeZoneInfo.Utc;
        if (ScheduleType == ScheduleType.Interval)
        {
            var minutes = IntervalMinutes ?? throw new BusinessRuleException($"{JobName}: an interval is required.");
            return afterUtc.AddMinutes(minutes);
        }

        var time = TimeOfDay ?? throw new BusinessRuleException($"{JobName}: a time of day is required.");
        var local = TimeZoneInfo.ConvertTime(afterUtc, zone);
        var date = DateOnly.FromDateTime(local.DateTime);

        for (var attempt = 0; attempt < 400; attempt++)
        {
            var candidateDate = ScheduleType switch
            {
                ScheduleType.Daily => date.AddDays(attempt),
                ScheduleType.LastDayOfMonth => LastDay(new DateOnly(date.Year, date.Month, 1).AddMonths(attempt)),
                ScheduleType.Monthly => OnDay(new DateOnly(date.Year, date.Month, 1).AddMonths(attempt),
                    DayOfMonth ?? throw new BusinessRuleException($"{JobName}: a day of month is required.")),
                _ => throw new BusinessRuleException($"Unsupported schedule type {ScheduleType}."),
            };

            var candidate = ToUtc(candidateDate.ToDateTime(time), zone);
            if (candidate > afterUtc)
            {
                return candidate;
            }
        }

        throw new BusinessRuleException($"{JobName}: no future occurrence could be calculated.");
    }

    /// <summary>The most recent occurrence at or before <paramref name="nowUtc"/> for calendar schedules.</summary>
    public DateTimeOffset? PreviousOccurrence(DateTimeOffset nowUtc) =>
        ScheduleType == ScheduleType.Interval ? null : ComputeNext(nowUtc.AddDays(-45)) is var first && first <= nowUtc ? Walk(first, nowUtc) : null;

    private DateTimeOffset Walk(DateTimeOffset occurrence, DateTimeOffset nowUtc)
    {
        while (ComputeNext(occurrence) is var next && next <= nowUtc)
        {
            occurrence = next;
        }

        return occurrence;
    }

    private static DateOnly LastDay(DateOnly monthStart) => monthStart.AddMonths(1).AddDays(-1);

    private static DateOnly OnDay(DateOnly monthStart, int day) =>
        new(monthStart.Year, monthStart.Month, Math.Min(day, DateTime.DaysInMonth(monthStart.Year, monthStart.Month)));

    private static DateTimeOffset ToUtc(DateTime local, TimeZoneInfo zone)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(unspecified))
        {
            unspecified = unspecified.AddHours(1);
        }

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(unspecified, zone), TimeSpan.Zero);
    }
}

/// <summary>Liveness record written by each scheduler worker instance.</summary>
public sealed class SchedulerHeartbeat : Entity
{
    public required string InstanceName { get; set; }
    public required string MachineName { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset LastBeatAt { get; set; }
    public string? Version { get; set; }
}
