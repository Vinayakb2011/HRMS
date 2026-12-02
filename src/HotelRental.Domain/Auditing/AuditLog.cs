using HotelRental.Domain.Common;

namespace HotelRental.Domain.Auditing;

public sealed class AuditLog : Entity
{
    public required string EntityType { get; set; }
    public string? EntityId { get; set; }
    public required string Action { get; set; }
    public string? OldValuesJson { get; set; }
    public string? NewValuesJson { get; set; }
    public string? ChangedFieldsJson { get; set; }
    public Guid? UserId { get; set; }
    public string? UserName { get; set; }
    public DateTimeOffset TimestampUtc { get; set; }
    public string? IpAddress { get; set; }
    public string? CorrelationId { get; set; }
    public string? Reason { get; set; }
    public required string Source { get; set; }
    public Guid? SchedulerExecutionId { get; set; }
}

public static class AuditActions
{
    public const string Create = "Create";
    public const string Update = "Update";
    public const string Enable = "Enable";
    public const string Disable = "Disable";
    public const string LogicalDelete = "LogicalDelete";
    public const string Login = "Login";
    public const string LoginFailed = "LoginFailed";
    public const string Logout = "Logout";
    public const string PasswordChange = "PasswordChange";
    public const string RefreshTokenReuse = "RefreshTokenReuse";
    public const string InvoiceGeneration = "InvoiceGeneration";
    public const string InvoiceApproval = "InvoiceApproval";
    public const string InvoiceCancellation = "InvoiceCancellation";
    public const string InvoiceReplacement = "InvoiceReplacement";
    public const string PaymentRecorded = "PaymentRecorded";
    public const string PdfGeneration = "PdfGeneration";
    public const string EmailSend = "EmailSend";
    public const string EmailRetry = "EmailRetry";
    public const string EmailResend = "EmailResend";
    public const string EmailCancel = "EmailCancel";
    public const string SchedulerExecution = "SchedulerExecution";
    public const string ManualSchedulerExecution = "ManualSchedulerExecution";
    public const string ConfigurationChange = "ConfigurationChange";
    public const string ElectricityApproval = "ElectricityApproval";
    public const string Import = "Import";
    public const string ReportExport = "ReportExport";
}

public static class AuditSources
{
    public const string Api = "Api";
    public const string Scheduler = "Scheduler";
    public const string System = "System";
}
