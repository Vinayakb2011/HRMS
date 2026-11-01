using System.Diagnostics;
using System.Net.Sockets;
using HotelRental.Application.Abstractions;
using HotelRental.Contracts.Email;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace HotelRental.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>"Smtp" for Gmail/SMTP relay, "Pickup" to write .eml files (development only).</summary>
    public string Provider { get; set; } = "Smtp";

    public string? Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public bool UseStartTls { get; set; } = true;
    public string? Username { get; set; }

    /// <summary>Gmail App Password; supply through user secrets or protected configuration only.</summary>
    public string? Password { get; set; }

    public string? SenderEmail { get; set; }
    public string SenderDisplayName { get; set; } = "Hotel Accounts";
    public string? ReplyToEmail { get; set; }
    public int TimeoutSeconds { get; set; } = 30;
    public int MaximumRetryCount { get; set; } = 5;
    public string PickupDirectory { get; set; } = "mail-pickup";
}

internal abstract class EmailSenderBase(IOptions<EmailOptions> options) : IEmailSender
{
    protected EmailOptions Options { get; } = options.Value;

    public int MaximumRetryCount => Math.Clamp(Options.MaximumRetryCount, 1, 10);

    public string? ReplyToEmail => Options.ReplyToEmail;

    public abstract Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken);

    public abstract Task<EmailSendResult> TestConnectionAsync(CancellationToken cancellationToken);

    public EmailSettingsResponse DescribeSettings(long maxAttachmentBytes) =>
        new(Options.Provider, Options.Host, Options.Port, Options.UseStartTls, Options.Username, !string.IsNullOrEmpty(Options.Password),
            Options.SenderEmail, Options.SenderDisplayName, Options.ReplyToEmail, Options.TimeoutSeconds, MaximumRetryCount, maxAttachmentBytes,
            Options.Provider.Equals("Pickup", StringComparison.OrdinalIgnoreCase) ? Options.PickupDirectory : null);

    protected MimeMessage BuildMime(EmailMessage message)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(Options.SenderDisplayName, Options.SenderEmail ?? Options.Username ?? "noreply@localhost"));
        mime.To.Add(MailboxAddress.Parse(message.To));
        foreach (var cc in message.Cc)
        {
            mime.Cc.Add(MailboxAddress.Parse(cc));
        }

        if (!string.IsNullOrWhiteSpace(message.ReplyTo))
        {
            mime.ReplyTo.Add(MailboxAddress.Parse(message.ReplyTo));
        }

        mime.Subject = message.Subject;
        mime.MessageId = MimeKit.Utils.MimeUtils.GenerateMessageId(
            (Options.SenderEmail ?? "hotel.local").Split('@').Last());
        var body = new BodyBuilder { HtmlBody = message.HtmlBody, TextBody = message.TextBody };
        if (message.Attachment is { } attachment)
        {
            body.Attachments.Add(attachment.FileName, attachment.Content, ContentType.Parse(attachment.ContentType));
        }

        mime.Body = body.ToMessageBody();
        return mime;
    }
}

/// <summary>Gmail (App Password) or any SMTP relay through MailKit. Errors are sanitised before they are stored or logged.</summary>
internal sealed class GmailSmtpEmailSender(IOptions<EmailOptions> options, ILogger<GmailSmtpEmailSender> logger) : EmailSenderBase(options)
{
    public override async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (NotConfigured() is { } notConfigured)
        {
            return notConfigured;
        }

        MimeMessage mime;
        try
        {
            mime = BuildMime(message);
        }
        catch (ParseException)
        {
            return EmailSendResult.Failure("INVALID_ADDRESS", "A recipient or reply-to address is not a valid email address.", isTransient: false);
        }

        using var client = new SmtpClient { Timeout = Options.TimeoutSeconds * 1000 };
        try
        {
            await ConnectAsync(client, cancellationToken);
            await client.SendAsync(mime, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
            return EmailSendResult.Success(mime.MessageId);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            var result = Classify(exception);
            logger.LogWarning("SMTP delivery failed with {ErrorCode} ({ExceptionType})", result.ErrorCode, exception.GetType().Name);
            return result;
        }
    }

    public override async Task<EmailSendResult> TestConnectionAsync(CancellationToken cancellationToken)
    {
        if (NotConfigured() is { } notConfigured)
        {
            return notConfigured;
        }

        using var client = new SmtpClient { Timeout = Options.TimeoutSeconds * 1000 };
        try
        {
            await ConnectAsync(client, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
            return EmailSendResult.Success(null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return Classify(exception);
        }
    }

    private async Task ConnectAsync(SmtpClient client, CancellationToken cancellationToken)
    {
        await client.ConnectAsync(Options.Host!, Options.Port,
            Options.UseStartTls ? SecureSocketOptions.StartTls : Options.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.Auto,
            cancellationToken);
        if (!string.IsNullOrEmpty(Options.Username))
        {
            await client.AuthenticateAsync(Options.Username, Options.Password ?? string.Empty, cancellationToken);
        }
    }

    private EmailSendResult? NotConfigured() =>
        string.IsNullOrWhiteSpace(Options.Host) || string.IsNullOrWhiteSpace(Options.SenderEmail ?? Options.Username)
            ? EmailSendResult.Failure("NOT_CONFIGURED", "Email delivery is not configured (Email:Host and Email:SenderEmail).", isTransient: true)
            : string.IsNullOrEmpty(Options.Password) && !string.IsNullOrEmpty(Options.Username)
                ? EmailSendResult.Failure("NOT_CONFIGURED", "The SMTP password (Gmail App Password) is not configured.", isTransient: true)
                : null;

    private static EmailSendResult Classify(Exception exception) => exception switch
    {
        AuthenticationException => EmailSendResult.Failure("AUTH_FAILED",
            "SMTP authentication failed. Check the username and Gmail App Password (normal Gmail passwords are not accepted).", isTransient: false),
        SmtpCommandException { ErrorCode: SmtpErrorCode.RecipientNotAccepted } command => EmailSendResult.Failure("RECIPIENT_REJECTED",
            $"The mail server rejected the recipient (SMTP {(int)command.StatusCode}).", isTransient: false),
        SmtpCommandException { ErrorCode: SmtpErrorCode.SenderNotAccepted } command => EmailSendResult.Failure("SENDER_REJECTED",
            $"The mail server rejected the sender address (SMTP {(int)command.StatusCode}).", isTransient: false),
        SmtpCommandException { ErrorCode: SmtpErrorCode.MessageNotAccepted } command => EmailSendResult.Failure("MESSAGE_REJECTED",
            $"The mail server rejected the message (SMTP {(int)command.StatusCode}).", isTransient: (int)command.StatusCode < 500),
        SmtpCommandException command => EmailSendResult.Failure("SMTP_ERROR", $"SMTP command failed (SMTP {(int)command.StatusCode}).",
            isTransient: (int)command.StatusCode < 500),
        SslHandshakeException => EmailSendResult.Failure("TLS_FAILED", "The secure (TLS) connection to the mail server failed.", isTransient: true),
        SmtpProtocolException => EmailSendResult.Failure("PROTOCOL_ERROR", "The mail server closed the connection unexpectedly.", isTransient: true),
        SocketException or IOException => EmailSendResult.Failure("NETWORK_ERROR", "The mail server could not be reached. Check the internet connection.", isTransient: true),
        OperationCanceledException or TimeoutException => EmailSendResult.Failure("TIMEOUT", "The mail server did not respond in time.", isTransient: true),
        _ => EmailSendResult.Failure("UNEXPECTED", $"Unexpected email error ({exception.GetType().Name}).", isTransient: true),
    };
}

/// <summary>Development sender: writes each message as an .eml file instead of sending it.</summary>
internal sealed class PickupDirectoryEmailSender(IOptions<EmailOptions> options, IHostEnvironment environment) : EmailSenderBase(options)
{
    public override async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var mime = BuildMime(message);
        var directory = Directory();
        System.IO.Directory.CreateDirectory(directory);
        var stopwatch = Stopwatch.StartNew();
        await mime.WriteToAsync(Path.Combine(directory, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.eml"), cancellationToken);
        stopwatch.Stop();
        return EmailSendResult.Success(mime.MessageId);
    }

    public override Task<EmailSendResult> TestConnectionAsync(CancellationToken cancellationToken)
    {
        System.IO.Directory.CreateDirectory(Directory());
        return Task.FromResult(EmailSendResult.Success(null));
    }

    private string Directory() =>
        Path.IsPathRooted(Options.PickupDirectory) ? Options.PickupDirectory : Path.Combine(environment.ContentRootPath, Options.PickupDirectory);
}
