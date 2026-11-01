using HotelRental.Application.Abstractions;
using HotelRental.Application.Auditing;
using HotelRental.Application.Common;
using HotelRental.Application.Scheduling;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Email;
using HotelRental.Domain.Auditing;
using HotelRental.Domain.Common;
using HotelRental.Domain.Email;
using HotelRental.Domain.Invoices;
using HotelRental.Domain.Scheduling;
using HotelRental.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Email;

public interface IEmailOutboxService
{
    Task<PagedResult<EmailOutboxSummaryResponse>> SearchAsync(EmailOutboxQuery query, CancellationToken cancellationToken);
    Task<EmailOutboxDetailResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<EmailOutboxSummaryResponse> RetryAsync(Guid id, CancellationToken cancellationToken);
    Task<EmailOutboxSummaryResponse> ResendAsync(Guid id, CancellationToken cancellationToken);
    Task<EmailOutboxSummaryResponse> CancelAsync(Guid id, CancellationToken cancellationToken);
    Task<EmailPreviewResponse> PreviewAsync(Guid id, CancellationToken cancellationToken);
    Task<DocumentContent> GetAttachmentAsync(Guid id, CancellationToken cancellationToken);
    Task<EmailOutboxSummaryResponse> ResendInvoiceAsync(Guid invoiceId, CancellationToken cancellationToken);
}

internal sealed class EmailOutboxService(
    IApplicationDbContext db,
    InvoiceEmailQueue invoiceQueue,
    IEmailSender sender,
    IDocumentStorage storage,
    IAuditService auditService,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IEmailOutboxService
{
    public Task<PagedResult<EmailOutboxSummaryResponse>> SearchAsync(EmailOutboxQuery query, CancellationToken cancellationToken)
    {
        var outbox = db.EmailOutbox.AsNoTracking();
        if (Enum.TryParse<EmailOutboxStatus>(query.Status, true, out var status))
        {
            outbox = outbox.Where(o => o.Status == status);
        }

        if (Enum.TryParse<EmailPurpose>(query.Purpose, true, out var purpose))
        {
            outbox = outbox.Where(o => o.Purpose == purpose);
        }

        if (query.InvoiceId is { } invoiceId)
        {
            outbox = outbox.Where(o => o.InvoiceId == invoiceId);
        }

        if (query.TenantId is { } tenantId)
        {
            outbox = outbox.Where(o => o.TenantId == tenantId);
        }

        if (query.HotelId is { } hotelId)
        {
            outbox = outbox.Where(o => o.HotelId == hotelId);
        }

        if (query.FromUtc is { } from)
        {
            outbox = outbox.Where(o => o.CreatedAt >= from);
        }

        if (query.ToUtc is { } to)
        {
            outbox = outbox.Where(o => o.CreatedAt <= to);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            outbox = outbox.Where(o => o.RecipientEmail.ToLower().Contains(term) || o.Subject.ToLower().Contains(term));
        }

        return Summaries(outbox.OrderByDescending(o => o.CreatedAt)).ToPagedResultAsync(query, cancellationToken);
    }

    public async Task<EmailOutboxDetailResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var outbox = await FindAsync(id, cancellationToken, tracking: false);
        var summary = await Summaries(db.EmailOutbox.AsNoTracking().Where(o => o.Id == id)).FirstAsync(cancellationToken);
        var attempts = await db.EmailAttempts.AsNoTracking().Where(a => a.EmailOutboxId == id).OrderBy(a => a.AttemptNumber)
            .Select(a => new EmailAttemptResponse(a.Id, a.AttemptNumber, a.AttemptedAt, a.Succeeded, a.ErrorCode, a.SanitizedError,
                a.ProviderMessageId, a.DurationMilliseconds, a.TriggeredBy))
            .ToListAsync(cancellationToken);
        return new EmailOutboxDetailResponse(summary, outbox.ReplyToEmail, outbox.GmailMessageId, attempts);
    }

    public async Task<EmailOutboxSummaryResponse> RetryAsync(Guid id, CancellationToken cancellationToken)
    {
        var outbox = await FindAsync(id, cancellationToken);
        if (outbox.Status is not (EmailOutboxStatus.Failed or EmailOutboxStatus.DeadLetter))
        {
            throw new BusinessRuleException($"Only failed emails can be retried; this email is {outbox.Status}.");
        }

        outbox.Status = EmailOutboxStatus.Pending;
        outbox.NextAttemptAt = timeProvider.GetUtcNow();
        outbox.MaxAttempts = Math.Max(outbox.MaxAttempts, outbox.AttemptCount + sender.MaximumRetryCount);
        await RequeueInvoiceAsync(outbox.InvoiceId, cancellationToken);
        auditService.Add(new AuditEvent(nameof(EmailOutbox), id.ToString(), AuditActions.EmailRetry));
        await db.SaveChangesAsync(cancellationToken);
        return await SummaryAsync(id, cancellationToken);
    }

    public async Task<EmailOutboxSummaryResponse> ResendAsync(Guid id, CancellationToken cancellationToken)
    {
        var original = await FindAsync(id, cancellationToken, tracking: false);
        if (original.Status is EmailOutboxStatus.Pending or EmailOutboxStatus.Processing)
        {
            throw new BusinessRuleException("The email is still waiting to be sent.");
        }

        var copy = new EmailOutbox
        {
            HotelId = original.HotelId,
            TenantId = original.TenantId,
            InvoiceId = original.InvoiceId,
            Purpose = original.Purpose,
            RecipientEmail = original.RecipientEmail,
            CcAddresses = original.CcAddresses,
            ReplyToEmail = original.ReplyToEmail,
            Subject = original.Subject,
            HtmlBody = original.HtmlBody,
            TextBody = original.TextBody,
            AttachmentPath = original.AttachmentPath,
            AttachmentFileName = original.AttachmentFileName,
            MaxAttempts = sender.MaximumRetryCount,
            NextAttemptAt = timeProvider.GetUtcNow(),
            ResendOfId = original.Id,
            CreatedAt = timeProvider.GetUtcNow(),
            CreatedBy = currentUser.UserName,
        };
        db.EmailOutbox.Add(copy);
        auditService.Add(new AuditEvent(nameof(EmailOutbox), copy.Id.ToString(), AuditActions.EmailResend, Reason: $"Resend of {original.Id}",
            NewValues: new { copy.RecipientEmail, copy.InvoiceId }));
        await db.SaveChangesAsync(cancellationToken);
        return await SummaryAsync(copy.Id, cancellationToken);
    }

    public async Task<EmailOutboxSummaryResponse> CancelAsync(Guid id, CancellationToken cancellationToken)
    {
        var outbox = await FindAsync(id, cancellationToken);
        if (outbox.Status is not (EmailOutboxStatus.Pending or EmailOutboxStatus.Failed or EmailOutboxStatus.DeadLetter))
        {
            throw new BusinessRuleException($"A {outbox.Status} email cannot be cancelled.");
        }

        outbox.Status = EmailOutboxStatus.Cancelled;
        auditService.Add(new AuditEvent(nameof(EmailOutbox), id.ToString(), AuditActions.EmailCancel));
        await db.SaveChangesAsync(cancellationToken);
        return await SummaryAsync(id, cancellationToken);
    }

    public async Task<EmailPreviewResponse> PreviewAsync(Guid id, CancellationToken cancellationToken)
    {
        var outbox = await FindAsync(id, cancellationToken, tracking: false);
        return new EmailPreviewResponse(outbox.Subject, outbox.HtmlBody, outbox.TextBody, outbox.RecipientEmail, outbox.CcAddresses, outbox.AttachmentFileName);
    }

    public async Task<DocumentContent> GetAttachmentAsync(Guid id, CancellationToken cancellationToken)
    {
        var outbox = await FindAsync(id, cancellationToken, tracking: false);
        return outbox.AttachmentPath is { } path
            ? storage.Open(path, outbox.AttachmentFileName ?? "attachment.pdf")
            : throw new NotFoundException("Email attachment", id);
    }

    public async Task<EmailOutboxSummaryResponse> ResendInvoiceAsync(Guid invoiceId, CancellationToken cancellationToken)
    {
        var invoice = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken)
                      ?? throw new NotFoundException(nameof(Invoice), invoiceId);
        if (invoice.IsVoid)
        {
            throw new BusinessRuleException($"A {invoice.InvoiceStatus} invoice cannot be emailed.");
        }

        var latest = await db.EmailOutbox.AsNoTracking()
            .Where(o => o.InvoiceId == invoiceId && o.Purpose == EmailPurpose.Invoice && o.Status != EmailOutboxStatus.Cancelled)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (latest is not null)
        {
            return latest.Status is EmailOutboxStatus.Failed or EmailOutboxStatus.DeadLetter
                ? await RetryAsync(latest.Id, cancellationToken)
                : await ResendAsync(latest.Id, cancellationToken);
        }

        var queued = await invoiceQueue.QueueAsync(invoiceId, null, cancellationToken)
                     ?? throw new BusinessRuleException("The invoice has no PDF yet; regenerate the PDF and try again.");
        auditService.Add(new AuditEvent(nameof(EmailOutbox), queued.Id.ToString(), AuditActions.EmailResend, NewValues: new { invoice.InvoiceNumber }));
        await db.SaveChangesAsync(cancellationToken);
        return await SummaryAsync(queued.Id, cancellationToken);
    }

    private async Task RequeueInvoiceAsync(Guid? invoiceId, CancellationToken cancellationToken)
    {
        if (invoiceId is { } id && await db.Invoices.FirstOrDefaultAsync(i => i.Id == id, cancellationToken) is { InvoiceStatus: InvoiceStatus.EmailFailed } invoice)
        {
            invoice.InvoiceStatus = InvoiceStatus.QueuedForEmail;
        }
    }

    private async Task<EmailOutbox> FindAsync(Guid id, CancellationToken cancellationToken, bool tracking = true) =>
        await (tracking ? db.EmailOutbox : db.EmailOutbox.AsNoTracking()).FirstOrDefaultAsync(o => o.Id == id, cancellationToken)
        ?? throw new NotFoundException("Email", id);

    private async Task<EmailOutboxSummaryResponse> SummaryAsync(Guid id, CancellationToken cancellationToken) =>
        await Summaries(db.EmailOutbox.AsNoTracking().Where(o => o.Id == id)).FirstAsync(cancellationToken);

    private IQueryable<EmailOutboxSummaryResponse> Summaries(IQueryable<EmailOutbox> outbox) =>
        from o in outbox
        join i in db.Invoices on o.InvoiceId equals i.Id into invoices
        from i in invoices.DefaultIfEmpty()
        select new EmailOutboxSummaryResponse(o.Id, o.HotelId, o.TenantId, o.InvoiceId, i == null ? null : i.InvoiceNumber, o.Purpose.ToString(),
            o.RecipientEmail, o.CcAddresses, o.Subject, o.AttachmentPath != null, o.Status.ToString(), o.AttemptCount, o.MaxAttempts, o.NextAttemptAt,
            o.LastAttemptAt, o.SentAt, o.LastErrorCode, o.SanitizedLastError, o.ResendOfId, o.CreatedAt, o.CreatedBy);
}

public interface IEmailTemplateService
{
    Task<IReadOnlyList<EmailTemplateResponse>> ListAsync(CancellationToken cancellationToken);
    Task<EmailTemplateResponse> UpdateAsync(string code, EmailTemplateRequest request, CancellationToken cancellationToken);
    Task<EmailPreviewResponse> PreviewAsync(string code, EmailTemplatePreviewRequest request, CancellationToken cancellationToken);
}

internal sealed class EmailTemplateService(IApplicationDbContext db, InvoiceEmailComposer composer) : IEmailTemplateService
{
    public async Task<IReadOnlyList<EmailTemplateResponse>> ListAsync(CancellationToken cancellationToken) =>
        (await db.EmailTemplates.AsNoTracking().OrderBy(t => t.Name).ToListAsync(cancellationToken)).Select(ToResponse).ToList();

    public async Task<EmailTemplateResponse> UpdateAsync(string code, EmailTemplateRequest request, CancellationToken cancellationToken)
    {
        var unknown = EmailTemplateRenderer.UnknownPlaceholders(code, request.SubjectTemplate, request.HtmlBodyTemplate, request.TextBodyTemplate).ToList();
        if (unknown.Count > 0)
        {
            throw new BusinessRuleException($"Unknown placeholders: {string.Join(", ", unknown.Select(u => $"{{{{{u}}}}}"))}.");
        }

        var template = await db.EmailTemplates.FirstOrDefaultAsync(t => t.Code == code, cancellationToken) ?? throw new NotFoundException("Email template", code);
        db.Entry(template).Property(t => t.RowVersion).OriginalValue = request.RowVersion;
        template.Name = request.Name.Trim();
        template.Description = request.Description?.Trim();
        template.SubjectTemplate = request.SubjectTemplate;
        template.HtmlBodyTemplate = request.HtmlBodyTemplate;
        template.TextBodyTemplate = request.TextBodyTemplate;
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(template);
    }

    public async Task<EmailPreviewResponse> PreviewAsync(string code, EmailTemplatePreviewRequest request, CancellationToken cancellationToken)
    {
        var stored = await db.EmailTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Code == code, cancellationToken)
                     ?? throw new NotFoundException("Email template", code);
        var template = request.Draft is { } draft
            ? new EmailTemplate { Code = code, Name = draft.Name, SubjectTemplate = draft.SubjectTemplate, HtmlBodyTemplate = draft.HtmlBodyTemplate, TextBodyTemplate = draft.TextBodyTemplate }
            : stored;
        if (EmailTemplateRenderer.ContainsActiveContent(template.HtmlBodyTemplate))
        {
            throw new BusinessRuleException("Templates cannot contain scripts, frames, forms, event handlers or javascript: links.");
        }

        if (code == EmailTemplateCodes.Invoice && request.InvoiceId is { } invoiceId)
        {
            var invoice = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken)
                          ?? throw new NotFoundException(nameof(Invoice), invoiceId);
            var rendered = await composer.ComposeAsync(invoice, template, cancellationToken);
            var snapshot = invoice.Snapshot;
            return new EmailPreviewResponse(rendered.Subject, rendered.HtmlBody, rendered.TextBody, snapshot.Tenant.Email, snapshot.Tenant.CcEmailAddresses,
                $"{invoice.InvoiceNumber.Replace('/', '-')}.pdf");
        }

        var sample = EmailTemplateRenderer.Placeholders.TryGetValue(code, out var names)
            ? names.ToDictionary(name => name, name => $"[{name}]")
            : new Dictionary<string, string>();
        var preview = EmailTemplateRenderer.Render(template.SubjectTemplate, template.HtmlBodyTemplate, template.TextBodyTemplate, sample);
        return new EmailPreviewResponse(preview.Subject, preview.HtmlBody, preview.TextBody, null, null, null);
    }

    private static EmailTemplateResponse ToResponse(EmailTemplate t) =>
        new(t.Id, t.Code, t.Name, t.Description, t.SubjectTemplate, t.HtmlBodyTemplate, t.TextBodyTemplate,
            EmailTemplateRenderer.Placeholders.TryGetValue(t.Code, out var names) ? names : [], t.UpdatedAt ?? t.CreatedAt, t.UpdatedBy ?? t.CreatedBy, t.RowVersion);
}

public interface IEmailSettingsService
{
    Task<EmailSettingsResponse> GetAsync(CancellationToken cancellationToken);
    Task<EmailTestResult> TestConnectionAsync(CancellationToken cancellationToken);
    Task<EmailTestResult> SendTestEmailAsync(TestEmailRequest request, CancellationToken cancellationToken);
}

internal sealed class EmailSettingsService(
    IApplicationDbContext db,
    IEmailSender sender,
    Settings.ISettingsService settings,
    IEmailDispatcher dispatcher,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IEmailSettingsService
{
    public async Task<EmailSettingsResponse> GetAsync(CancellationToken cancellationToken) =>
        sender.DescribeSettings(long.Parse(await settings.GetAsync(SettingKeys.MaxAttachmentBytes, cancellationToken)));

    public async Task<EmailTestResult> TestConnectionAsync(CancellationToken cancellationToken)
    {
        var result = await sender.TestConnectionAsync(cancellationToken);
        return new EmailTestResult(result.Succeeded, result.Succeeded ? "Connected and authenticated successfully." : result.SanitizedError ?? "Connection failed.", null);
    }

    public async Task<EmailTestResult> SendTestEmailAsync(TestEmailRequest request, CancellationToken cancellationToken)
    {
        var template = await db.EmailTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Code == EmailTemplateCodes.Test, cancellationToken)
                       ?? DefaultEmailTemplates.All.First(t => t.Code == EmailTemplateCodes.Test);
        var now = timeProvider.GetUtcNow();
        var rendered = EmailTemplateRenderer.Render(template.SubjectTemplate, template.HtmlBodyTemplate, template.TextBodyTemplate,
            new Dictionary<string, string> { ["SentAt"] = now.ToString("u"), ["MachineName"] = Environment.MachineName });
        var outbox = new EmailOutbox
        {
            Purpose = EmailPurpose.Test,
            RecipientEmail = request.To.Trim(),
            ReplyToEmail = sender.ReplyToEmail,
            Subject = rendered.Subject,
            HtmlBody = rendered.HtmlBody,
            TextBody = rendered.TextBody,
            MaxAttempts = 1,
            NextAttemptAt = now,
            CreatedAt = now,
            CreatedBy = currentUser.UserName,
        };
        db.EmailOutbox.Add(outbox);
        await db.SaveChangesAsync(cancellationToken);
        await dispatcher.DispatchOneAsync(outbox.Id, "Manual", cancellationToken);
        db.ChangeTracker.Clear();
        var sent = await db.EmailOutbox.AsNoTracking().FirstAsync(o => o.Id == outbox.Id, cancellationToken);
        return sent.Status == EmailOutboxStatus.Sent
            ? new EmailTestResult(true, $"Test email sent to {sent.RecipientEmail}.", sent.GmailMessageId)
            : new EmailTestResult(false, sent.SanitizedLastError ?? "The test email could not be sent.", null);
    }
}

internal sealed class InvoiceEmailDispatchJob(IEmailDispatcher dispatcher) : IScheduledJob
{
    public string JobName => JobNames.InvoiceEmailDispatch;

    public async Task<JobResult> ExecuteAsync(JobContext context, CancellationToken cancellationToken)
    {
        var sent = await dispatcher.DispatchDueAsync(50, "Scheduler", cancellationToken);
        return new JobResult("Completed", sent == 0 ? "No emails were due." : $"{sent} email(s) sent.", sent);
    }
}

internal sealed class FailedEmailRetryJob(IEmailDispatcher dispatcher) : IScheduledJob
{
    public string JobName => JobNames.FailedEmailRetry;

    public async Task<JobResult> ExecuteAsync(JobContext context, CancellationToken cancellationToken)
    {
        var released = await dispatcher.ReleaseStaleAsync(cancellationToken);
        var sent = await dispatcher.DispatchDueAsync(50, "Retry", cancellationToken);
        return new JobResult("Completed", $"{released} interrupted delivery(ies) released; {sent} email(s) sent.", released + sent);
    }
}
