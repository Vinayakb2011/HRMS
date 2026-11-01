using System.Diagnostics;
using System.Globalization;
using HotelRental.Application.Abstractions;
using HotelRental.Application.Auditing;
using HotelRental.Application.Invoices;
using HotelRental.Application.Settings;
using HotelRental.Domain.Auditing;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Common;
using HotelRental.Domain.Email;
using HotelRental.Domain.Invoices;
using HotelRental.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelRental.Application.Email;

internal sealed class InvoiceEmailComposer(IApplicationDbContext db)
{
    public async Task<RenderedEmail> ComposeAsync(Invoice invoice, EmailTemplate? draft, CancellationToken cancellationToken)
    {
        var template = draft ?? await db.EmailTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Code == EmailTemplateCodes.Invoice, cancellationToken)
                       ?? DefaultEmailTemplates.All.First(t => t.Code == EmailTemplateCodes.Invoice);
        return EmailTemplateRenderer.Render(template.SubjectTemplate, template.HtmlBodyTemplate, template.TextBodyTemplate, Values(invoice));
    }

    public static IReadOnlyDictionary<string, string> Values(Invoice invoice)
    {
        var snapshot = invoice.Snapshot;
        var hotel = snapshot.Hotel;
        var address = hotel.Address;
        var upi = InvoicePdfService.BuildUpiUri(invoice, snapshot) is null ? null : snapshot.Bank?.UpiId;
        var guidance = invoice.InvoiceCategory == InvoiceCategory.CreditNote
            ? "This credit note will be adjusted against your outstanding balance."
            : string.Join(" ", new[]
            {
                hotel.PaymentInstructions ?? "Please pay by the due date using the bank details on the invoice, quoting the invoice number.",
                upi is null ? null : $"You can also pay by UPI to {upi} using the QR code on the invoice.",
            }.Where(s => s is not null));
        return new Dictionary<string, string>
        {
            ["TenantName"] = snapshot.Tenant.LegalName,
            ["BillingMonth"] = new DateOnly(invoice.BillingYear, invoice.BillingMonth, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            ["InvoiceCategory"] = InvoicePdfService.CategoryLabel(invoice.InvoiceCategory),
            ["InvoiceNumber"] = invoice.InvoiceNumber,
            ["InvoiceDate"] = invoice.InvoiceDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
            ["DueDate"] = invoice.DueDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
            ["TotalAmount"] = IndianCurrency.Format(invoice.TotalAmount),
            ["AmountInWords"] = invoice.AmountInWords,
            ["HotelName"] = hotel.DisplayName,
            ["HotelLegalName"] = hotel.LegalName,
            ["HotelPhone"] = hotel.Phone,
            ["HotelEmail"] = hotel.Email,
            ["HotelAddress"] = string.Join(", ", new[] { address.Line1, address.Line2, address.City, $"{address.State} - {address.PostalCode}" }
                .Where(p => !string.IsNullOrWhiteSpace(p))),
            ["PaymentGuidance"] = guidance,
            ["UpiId"] = upi ?? string.Empty,
        };
    }
}

/// <summary>Queues the invoice email after the PDF exists (Order 20), honouring the auto-queue and approval settings.</summary>
internal sealed class InvoiceEmailQueue(
    IApplicationDbContext db,
    InvoiceEmailComposer composer,
    ISettingsService settings,
    IEmailSender sender,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ILogger<InvoiceEmailQueue> logger) : IInvoiceGeneratedHandler, IInvoiceApprovedHandler
{
    public int Order => 20;

    public async Task OnGeneratedAsync(Guid invoiceId, CancellationToken cancellationToken)
    {
        if (!await settings.GetBoolAsync(SettingKeys.AutoQueueEmails, cancellationToken) ||
            await settings.GetBoolAsync(SettingKeys.RequireInvoiceApproval, cancellationToken))
        {
            return;
        }

        await QueueAsync(invoiceId, resendOf: null, cancellationToken);
    }

    public async Task OnApprovedAsync(Guid invoiceId, CancellationToken cancellationToken)
    {
        if (await settings.GetBoolAsync(SettingKeys.AutoQueueEmails, cancellationToken))
        {
            await QueueAsync(invoiceId, resendOf: null, cancellationToken);
        }
    }

    public async Task<EmailOutbox?> QueueAsync(Guid invoiceId, Guid? resendOf, CancellationToken cancellationToken)
    {
        var invoice = await db.Invoices.FirstAsync(i => i.Id == invoiceId, cancellationToken);
        if (resendOf is null && await db.EmailOutbox.AnyAsync(o => o.InvoiceId == invoiceId && o.Purpose == EmailPurpose.Invoice &&
                                                                   o.Status != EmailOutboxStatus.Cancelled, cancellationToken))
        {
            return null;
        }

        if (invoice.PdfFilePath is null)
        {
            logger.LogWarning("Invoice {InvoiceId} has no PDF; email not queued", invoiceId);
            return null;
        }

        var snapshot = invoice.Snapshot;
        var email = await composer.ComposeAsync(invoice, null, cancellationToken);
        var outbox = new EmailOutbox
        {
            HotelId = invoice.HotelId,
            TenantId = invoice.TenantId,
            InvoiceId = invoice.Id,
            Purpose = EmailPurpose.Invoice,
            RecipientEmail = snapshot.Tenant.Email,
            CcAddresses = snapshot.Tenant.CcEmailAddresses,
            ReplyToEmail = sender.ReplyToEmail ?? snapshot.Hotel.Email,
            Subject = email.Subject,
            HtmlBody = email.HtmlBody,
            TextBody = email.TextBody,
            AttachmentPath = invoice.PdfFilePath,
            AttachmentFileName = $"{invoice.InvoiceNumber.Replace('/', '-')}.pdf",
            MaxAttempts = sender.MaximumRetryCount,
            NextAttemptAt = timeProvider.GetUtcNow(),
            ResendOfId = resendOf,
            CreatedAt = timeProvider.GetUtcNow(),
            CreatedBy = currentUser.UserName ?? currentUser.Source,
        };
        db.EmailOutbox.Add(outbox);
        if (invoice.InvoiceStatus is InvoiceStatus.Generated or InvoiceStatus.Approved or InvoiceStatus.EmailFailed)
        {
            invoice.InvoiceStatus = InvoiceStatus.QueuedForEmail;
        }

        await db.SaveChangesAsync(cancellationToken);
        return outbox;
    }
}

public interface IEmailDispatcher
{
    Task<int> DispatchDueAsync(int batchSize, string triggeredBy, CancellationToken cancellationToken);

    Task DispatchOneAsync(Guid outboxId, string triggeredBy, CancellationToken cancellationToken);

    Task<int> ReleaseStaleAsync(CancellationToken cancellationToken);
}

internal sealed class EmailDispatcher(
    IApplicationDbContext db,
    IEmailSender sender,
    IDocumentStorage storage,
    ISettingsService settings,
    IAuditService auditService,
    TimeProvider timeProvider,
    ILogger<EmailDispatcher> logger) : IEmailDispatcher
{
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(10);

    public async Task<int> DispatchDueAsync(int batchSize, string triggeredBy, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var candidates = await db.EmailOutbox.AsNoTracking()
            .Where(o => (o.Status == EmailOutboxStatus.Pending || o.Status == EmailOutboxStatus.Failed) && o.NextAttemptAt <= now)
            .OrderBy(o => o.NextAttemptAt)
            .Select(o => o.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
        var sent = 0;
        foreach (var id in candidates)
        {
            if (await SendAsync(id, triggeredBy, cancellationToken))
            {
                sent++;
            }
        }

        return sent;
    }

    public Task DispatchOneAsync(Guid outboxId, string triggeredBy, CancellationToken cancellationToken) =>
        SendAsync(outboxId, triggeredBy, cancellationToken);

    public async Task<int> ReleaseStaleAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        return await db.EmailOutbox
            .Where(o => o.Status == EmailOutboxStatus.Processing && o.LockedUntil < now)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, EmailOutboxStatus.Failed).SetProperty(o => o.NextAttemptAt, now)
                .SetProperty(o => o.LockedUntil, (DateTimeOffset?)null)
                .SetProperty(o => o.SanitizedLastError, "Delivery was interrupted; it will be retried."), cancellationToken);
    }

    private async Task<bool> SendAsync(Guid id, string triggeredBy, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var claimed = await db.EmailOutbox
            .Where(o => o.Id == id && (o.Status == EmailOutboxStatus.Pending || o.Status == EmailOutboxStatus.Failed))
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, EmailOutboxStatus.Processing).SetProperty(o => o.LockedUntil, now + LockDuration),
                cancellationToken);
        if (claimed == 0)
        {
            return false;
        }

        db.ChangeTracker.Clear();
        var outbox = await db.EmailOutbox.FirstAsync(o => o.Id == id, cancellationToken);
        if (outbox.InvoiceId is { } voidCheckId &&
            await db.Invoices.AnyAsync(i => i.Id == voidCheckId &&
                                            (i.InvoiceStatus == InvoiceStatus.Cancelled || i.InvoiceStatus == InvoiceStatus.Replaced), cancellationToken))
        {
            outbox.Status = EmailOutboxStatus.Cancelled;
            outbox.LockedUntil = null;
            outbox.SanitizedLastError = "Not sent: the invoice was cancelled or replaced.";
            await db.SaveChangesAsync(cancellationToken);
            return false;
        }

        var stopwatch = Stopwatch.StartNew();
        EmailSendResult result;
        try
        {
            result = await sender.SendAsync(await BuildMessageAsync(outbox, cancellationToken), cancellationToken);
        }
        catch (DomainException exception)
        {
            result = EmailSendResult.Failure("ATTACHMENT_INVALID", exception.Message, isTransient: false);
        }

        stopwatch.Stop();
        outbox.AttemptCount++;
        outbox.LastAttemptAt = now;
        outbox.LockedUntil = null;
        db.EmailAttempts.Add(new EmailAttempt
        {
            EmailOutboxId = outbox.Id,
            AttemptNumber = outbox.AttemptCount,
            AttemptedAt = now,
            Succeeded = result.Succeeded,
            ErrorCode = result.ErrorCode,
            SanitizedError = result.SanitizedError,
            ProviderMessageId = result.MessageId,
            DurationMilliseconds = stopwatch.ElapsedMilliseconds,
            TriggeredBy = triggeredBy,
        });

        var invoice = outbox.InvoiceId is { } invoiceId ? await db.Invoices.FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken) : null;
        if (result.Succeeded)
        {
            outbox.Status = EmailOutboxStatus.Sent;
            outbox.SentAt = now;
            outbox.GmailMessageId = result.MessageId;
            outbox.LastErrorCode = null;
            outbox.SanitizedLastError = null;
            if (invoice is not null)
            {
                invoice.SentAt ??= now;
                if (invoice.InvoiceStatus is InvoiceStatus.QueuedForEmail or InvoiceStatus.EmailFailed or InvoiceStatus.Generated or InvoiceStatus.Approved)
                {
                    invoice.InvoiceStatus = InvoiceStatus.Sent;
                }
            }
        }
        else
        {
            outbox.LastErrorCode = result.ErrorCode;
            outbox.SanitizedLastError = result.SanitizedError;
            if (!result.IsTransient || outbox.AttemptCount >= outbox.MaxAttempts)
            {
                outbox.Status = EmailOutboxStatus.DeadLetter;
                if (invoice is { InvoiceStatus: InvoiceStatus.QueuedForEmail })
                {
                    invoice.InvoiceStatus = InvoiceStatus.EmailFailed;
                }
            }
            else
            {
                outbox.Status = EmailOutboxStatus.Failed;
                outbox.NextAttemptAt = now + EmailOutbox.RetryDelay(outbox.AttemptCount);
            }

            logger.LogWarning("Email {OutboxId} attempt {Attempt} failed: {Code}", outbox.Id, outbox.AttemptCount, result.ErrorCode);
        }

        auditService.Add(new AuditEvent(nameof(EmailOutbox), outbox.Id.ToString(), AuditActions.EmailSend,
            Reason: result.Succeeded ? null : result.SanitizedError,
            NewValues: new { outbox.RecipientEmail, outbox.Status, outbox.AttemptCount, outbox.InvoiceId, result.ErrorCode }));
        await db.SaveChangesAsync(cancellationToken);
        return result.Succeeded;
    }

    private async Task<EmailMessage> BuildMessageAsync(EmailOutbox outbox, CancellationToken cancellationToken)
    {
        EmailAttachment? attachment = null;
        if (outbox.AttachmentPath is { } path)
        {
            var content = storage.Open(path, outbox.AttachmentFileName ?? "attachment.pdf");
            await using var stream = content.Content;
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken);
            var maxBytes = long.Parse(await settings.GetAsync(SettingKeys.MaxAttachmentBytes, cancellationToken), CultureInfo.InvariantCulture);
            if (buffer.Length > maxBytes)
            {
                throw new BusinessRuleException($"The attachment ({buffer.Length / 1024} KB) exceeds the {maxBytes / 1024} KB limit.");
            }

            attachment = new EmailAttachment(content.FileName, content.ContentType, buffer.ToArray());
        }

        return new EmailMessage(outbox.RecipientEmail, outbox.CcList, outbox.ReplyToEmail, outbox.Subject, outbox.HtmlBody, outbox.TextBody, attachment);
    }
}

/// <summary>Queues administrator notifications (for example the electricity reminder) through the outbox.</summary>
internal sealed class OutboxAdminNotifier(IApplicationDbContext db, IEmailSender sender, TimeProvider timeProvider) : IAdminNotifier
{
    public async Task NotifyAsync(IReadOnlyList<string> recipients, string subject, string htmlBody, string textBody, Guid? hotelId,
        CancellationToken cancellationToken)
    {
        foreach (var recipient in recipients.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            db.EmailOutbox.Add(new EmailOutbox
            {
                HotelId = hotelId,
                Purpose = EmailPurpose.Notification,
                RecipientEmail = recipient,
                Subject = subject,
                HtmlBody = htmlBody,
                TextBody = textBody,
                MaxAttempts = sender.MaximumRetryCount,
                NextAttemptAt = timeProvider.GetUtcNow(),
                CreatedAt = timeProvider.GetUtcNow(),
                CreatedBy = "scheduler",
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
