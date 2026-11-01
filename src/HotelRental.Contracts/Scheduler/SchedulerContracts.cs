namespace HotelRental.Contracts.Scheduler;

public sealed record SchedulerConfigurationResponse(
    Guid Id, string JobName, string DisplayName, string? Description, string ScheduleType, int? DayOfMonth, TimeOnly? TimeOfDay,
    int? IntervalMinutes, string TimeZoneId, bool IsEnabled, DateTimeOffset? LastRunAt, DateTimeOffset? NextRunAt, string? LastStatus,
    string? LastMessage, DateTimeOffset? UpdatedAt, string? UpdatedBy);

public sealed record SchedulerConfigurationRequest
{
    public string ScheduleType { get; init; } = "Monthly";
    public int? DayOfMonth { get; init; }
    public TimeOnly? TimeOfDay { get; init; }
    public int? IntervalMinutes { get; init; }
    public string TimeZoneId { get; init; } = "Asia/Kolkata";
    public bool IsEnabled { get; init; } = true;
}

public sealed record SchedulerStatusResponse
{
    public bool WorkerOnline { get; init; }
    public DateTimeOffset? LastHeartbeatAt { get; init; }
    public string? WorkerMachine { get; init; }
    public DateTimeOffset? NextMonthlyRunAt { get; init; }
    public string? CurrentMonthBillingStatus { get; init; }
    public Guid? CurrentMonthExecutionId { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = [];
}
