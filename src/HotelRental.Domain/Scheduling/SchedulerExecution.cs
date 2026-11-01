using HotelRental.Domain.Common;

namespace HotelRental.Domain.Scheduling;

public enum ExecutionStatus
{
    Scheduled,
    Running,
    PartiallyCompleted,
    Completed,
    Failed,
    Cancelled,
}

public enum TriggerSource
{
    Scheduler,
    Recovery,
    Manual,
}

public enum ExecutionItemStatus
{
    Succeeded,
    AlreadyInvoiced,
    Skipped,
    Held,
    Failed,
}

public static class JobNames
{
    public const string MonthlyInvoiceGeneration = "MonthlyInvoiceGeneration";
    public const string InvoiceEmailDispatch = "InvoiceEmailDispatch";
    public const string ElectricityEntryReminder = "ElectricityEntryReminder";
    public const string OverdueStatusUpdate = "OverdueStatusUpdate";
    public const string FailedEmailRetry = "FailedEmailRetry";
    public const string SchedulerRecovery = "SchedulerRecovery";
    public const string TemporaryFileCleanup = "TemporaryFileCleanup";
}

public sealed class SchedulerExecution : Entity
{
    public required string JobName { get; set; }
    public DateTimeOffset? ScheduledFireTime { get; set; }
    public DateTimeOffset ActualStartTime { get; set; }
    public DateTimeOffset? CompletionTime { get; set; }
    public int? BillingYear { get; set; }
    public int? BillingMonth { get; set; }
    public Guid? HotelId { get; set; }
    public ExecutionStatus Status { get; set; } = ExecutionStatus.Running;
    public int TotalTenants { get; set; }
    public int SuccessfulTenants { get; set; }
    public int FailedTenants { get; set; }
    public int SkippedTenants { get; set; }
    public int TotalInvoices { get; set; }
    public int TotalEmails { get; set; }
    public string? ErrorSummary { get; set; }
    public TriggerSource TriggeredBy { get; set; }
    public Guid? TriggeredByUserId { get; set; }
    public string? TriggeredByUserName { get; set; }

    /// <summary>Concurrency guard: only one running execution may hold a given lock key.</summary>
    public string? LockKey { get; set; }

    public List<SchedulerExecutionItem> Items { get; set; } = [];
}

public sealed class SchedulerExecutionItem : Entity
{
    public Guid SchedulerExecutionId { get; set; }
    public Guid? HotelId { get; set; }
    public Guid? TenantId { get; set; }
    public string? TenantName { get; set; }
    public Guid? RentalAgreementId { get; set; }
    public string? AgreementNumber { get; set; }
    public string? ChargeDescription { get; set; }
    public ExecutionItemStatus Status { get; set; }
    public Guid? InvoiceId { get; set; }
    public string? InvoiceNumber { get; set; }
    public string? Message { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
