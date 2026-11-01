using HotelRental.Contracts.Email;
using HotelRental.Domain.Email;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Abstractions;

public partial interface IApplicationDbContext
{
    DbSet<EmailTemplate> EmailTemplates { get; }
    DbSet<EmailOutbox> EmailOutbox { get; }
    DbSet<EmailAttempt> EmailAttempts { get; }
}

public sealed record EmailAttachment(string FileName, string ContentType, byte[] Content);

public sealed record EmailMessage(
    string To, IReadOnlyList<string> Cc, string? ReplyTo, string Subject, string HtmlBody, string TextBody, EmailAttachment? Attachment);

/// <param name="IsTransient">False for errors that retrying cannot fix (authentication, rejected recipient).</param>
public sealed record EmailSendResult(bool Succeeded, string? MessageId, string? ErrorCode, string? SanitizedError, bool IsTransient)
{
    public static EmailSendResult Success(string? messageId) => new(true, messageId, null, null, false);

    public static EmailSendResult Failure(string code, string sanitizedError, bool isTransient) => new(false, null, code, sanitizedError, isTransient);
}

/// <summary>Email provider abstraction; Gmail SMTP can be replaced without changing invoice logic.</summary>
public interface IEmailSender
{
    Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken);

    Task<EmailSendResult> TestConnectionAsync(CancellationToken cancellationToken);

    /// <summary>Configuration with secrets removed.</summary>
    EmailSettingsResponse DescribeSettings(long maxAttachmentBytes);

    int MaximumRetryCount { get; }

    string? ReplyToEmail { get; }
}
