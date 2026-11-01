using HotelRental.Domain.Common;

namespace HotelRental.Domain.Email;

public enum EmailOutboxStatus
{
    Pending,
    Processing,
    Sent,
    Failed,
    DeadLetter,
    Cancelled,
}

public enum EmailPurpose
{
    Invoice,
    Notification,
    PasswordReset,
    Test,
}

public static class EmailTemplateCodes
{
    public const string Invoice = "InvoiceEmail";
    public const string ElectricityReminder = "ElectricityReminder";
    public const string PasswordReset = "PasswordReset";
    public const string Test = "TestEmail";
}

public sealed class EmailTemplate : AuditableEntity
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string SubjectTemplate { get; set; }
    public required string HtmlBodyTemplate { get; set; }
    public required string TextBodyTemplate { get; set; }
}

public sealed class EmailOutbox : Entity
{
    public Guid? HotelId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? InvoiceId { get; set; }
    public EmailPurpose Purpose { get; set; }
    public required string RecipientEmail { get; set; }
    public string? CcAddresses { get; set; }
    public string? ReplyToEmail { get; set; }
    public required string Subject { get; set; }
    public required string HtmlBody { get; set; }
    public required string TextBody { get; set; }
    public string? AttachmentPath { get; set; }
    public string? AttachmentFileName { get; set; }
    public EmailOutboxStatus Status { get; set; } = EmailOutboxStatus.Pending;
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? LastAttemptAt { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public DateTimeOffset? SentAt { get; set; }

    /// <summary>Provider message identifier (the Message-ID header for SMTP/Gmail).</summary>
    public string? GmailMessageId { get; set; }

    public string? LastErrorCode { get; set; }
    public string? SanitizedLastError { get; set; }
    public Guid? ResendOfId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string? CreatedBy { get; set; }

    public IReadOnlyList<string> CcList =>
        string.IsNullOrWhiteSpace(CcAddresses)
            ? []
            : CcAddresses.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Bounded exponential backoff: 2, 4, 8, 16 ... minutes, capped at 6 hours.</summary>
    public static TimeSpan RetryDelay(int attemptCount) =>
        TimeSpan.FromMinutes(Math.Min(2 * Math.Pow(2, Math.Max(0, attemptCount - 1)), 360));
}

public sealed class EmailAttempt : Entity
{
    public Guid EmailOutboxId { get; set; }
    public int AttemptNumber { get; set; }
    public DateTimeOffset AttemptedAt { get; set; }
    public bool Succeeded { get; set; }
    public string? ErrorCode { get; set; }
    public string? SanitizedError { get; set; }
    public string? ProviderMessageId { get; set; }
    public long DurationMilliseconds { get; set; }
    public required string TriggeredBy { get; set; }
}
