namespace HotelRental.Contracts.Email;

public sealed record EmailOutboxSummaryResponse(
    Guid Id, Guid? HotelId, Guid? TenantId, Guid? InvoiceId, string? InvoiceNumber, string Purpose, string RecipientEmail, string? CcAddresses,
    string Subject, bool HasAttachment, string Status, int AttemptCount, int MaxAttempts, DateTimeOffset NextAttemptAt, DateTimeOffset? LastAttemptAt,
    DateTimeOffset? SentAt, string? LastErrorCode, string? SanitizedLastError, Guid? ResendOfId, DateTimeOffset CreatedAt, string? CreatedBy);

public sealed record EmailAttemptResponse(
    Guid Id, int AttemptNumber, DateTimeOffset AttemptedAt, bool Succeeded, string? ErrorCode, string? SanitizedError, string? ProviderMessageId,
    long DurationMilliseconds, string TriggeredBy);

public sealed record EmailOutboxDetailResponse(EmailOutboxSummaryResponse Summary, string? ReplyToEmail, string? GmailMessageId,
    IReadOnlyList<EmailAttemptResponse> Attempts);

public sealed record EmailPreviewResponse(string Subject, string HtmlBody, string TextBody, string? RecipientEmail, string? CcAddresses,
    string? AttachmentFileName);

public sealed class EmailOutboxQuery : Common.PageQuery
{
    public string? Status { get; set; }
    public string? Purpose { get; set; }
    public Guid? InvoiceId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? HotelId { get; set; }
    public DateTimeOffset? FromUtc { get; set; }
    public DateTimeOffset? ToUtc { get; set; }
}

public sealed record EmailTemplateResponse(
    Guid Id, string Code, string Name, string? Description, string SubjectTemplate, string HtmlBodyTemplate, string TextBodyTemplate,
    IReadOnlyList<string> Placeholders, DateTimeOffset? UpdatedAt, string? UpdatedBy, uint RowVersion);

public sealed record EmailTemplateRequest(string Name, string? Description, string SubjectTemplate, string HtmlBodyTemplate, string TextBodyTemplate,
    uint RowVersion);

public sealed record EmailTemplatePreviewRequest(Guid? InvoiceId, EmailTemplateRequest? Draft);

public sealed record EmailSettingsResponse(
    string Provider, string? Host, int? Port, bool UseStartTls, string? Username, bool PasswordConfigured, string? SenderEmail,
    string? SenderDisplayName, string? ReplyToEmail, int TimeoutSeconds, int MaximumRetryCount, long MaxAttachmentBytes, string? PickupDirectory);

public sealed record EmailTestResult(bool Succeeded, string Message, string? MessageId);

public sealed record TestEmailRequest(string To);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Email, string Token, string NewPassword);
