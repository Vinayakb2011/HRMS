using HotelRental.Application.Email;
using HotelRental.Application.Security;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Email;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelRental.Api.Controllers;

[ApiController]
[Route("api/v1/email-outbox")]
[Authorize(Policy = Permissions.EmailView)]
public sealed class EmailOutboxController(IEmailOutboxService outbox) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<EmailOutboxSummaryResponse>> Search([FromQuery] EmailOutboxQuery query, CancellationToken cancellationToken) =>
        outbox.SearchAsync(query, cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<EmailOutboxDetailResponse> Get(Guid id, CancellationToken cancellationToken) => outbox.GetAsync(id, cancellationToken);

    [HttpGet("{id:guid}/preview")]
    public Task<EmailPreviewResponse> Preview(Guid id, CancellationToken cancellationToken) => outbox.PreviewAsync(id, cancellationToken);

    [HttpGet("{id:guid}/attachment")]
    public async Task<IActionResult> Attachment(Guid id, CancellationToken cancellationToken)
    {
        var attachment = await outbox.GetAttachmentAsync(id, cancellationToken);
        return File(attachment.Content, attachment.ContentType, attachment.FileName);
    }

    [HttpPost("{id:guid}/retry")]
    [Authorize(Policy = Permissions.EmailManage)]
    public Task<EmailOutboxSummaryResponse> Retry(Guid id, CancellationToken cancellationToken) => outbox.RetryAsync(id, cancellationToken);

    [HttpPost("{id:guid}/resend")]
    [Authorize(Policy = Permissions.EmailManage)]
    public Task<EmailOutboxSummaryResponse> Resend(Guid id, CancellationToken cancellationToken) => outbox.ResendAsync(id, cancellationToken);

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = Permissions.EmailManage)]
    public Task<EmailOutboxSummaryResponse> Cancel(Guid id, CancellationToken cancellationToken) => outbox.CancelAsync(id, cancellationToken);
}

[ApiController]
[Route("api/v1/invoices/{invoiceId:guid}")]
[Authorize(Policy = Permissions.InvoicesView)]
public sealed class InvoiceEmailsController(IEmailOutboxService outbox) : ControllerBase
{
    [HttpGet("emails")]
    public Task<PagedResult<EmailOutboxSummaryResponse>> History(Guid invoiceId, CancellationToken cancellationToken) =>
        outbox.SearchAsync(new EmailOutboxQuery { InvoiceId = invoiceId, PageSize = 100 }, cancellationToken);

    [HttpPost("resend")]
    [Authorize(Policy = Permissions.EmailManage)]
    public Task<EmailOutboxSummaryResponse> Resend(Guid invoiceId, CancellationToken cancellationToken) =>
        outbox.ResendInvoiceAsync(invoiceId, cancellationToken);
}

[ApiController]
[Route("api/v1/email-templates")]
[Authorize(Policy = Permissions.ConfigurationManage)]
public sealed class EmailTemplatesController(IEmailTemplateService templates) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<EmailTemplateResponse>> List(CancellationToken cancellationToken) => templates.ListAsync(cancellationToken);

    [HttpPut("{code}")]
    public Task<EmailTemplateResponse> Update(string code, EmailTemplateRequest request, CancellationToken cancellationToken) =>
        templates.UpdateAsync(code, request, cancellationToken);

    [HttpPost("{code}/preview")]
    public Task<EmailPreviewResponse> Preview(string code, EmailTemplatePreviewRequest request, CancellationToken cancellationToken) =>
        templates.PreviewAsync(code, request, cancellationToken);
}

[ApiController]
[Route("api/v1/email-settings")]
[Authorize(Policy = Permissions.ConfigurationManage)]
public sealed class EmailSettingsController(IEmailSettingsService settings) : ControllerBase
{
    [HttpGet]
    public Task<EmailSettingsResponse> Get(CancellationToken cancellationToken) => settings.GetAsync(cancellationToken);

    [HttpPost("test-connection")]
    public Task<EmailTestResult> TestConnection(CancellationToken cancellationToken) => settings.TestConnectionAsync(cancellationToken);

    [HttpPost("test-email")]
    public Task<EmailTestResult> TestEmail(TestEmailRequest request, CancellationToken cancellationToken) =>
        settings.SendTestEmailAsync(request, cancellationToken);
}
