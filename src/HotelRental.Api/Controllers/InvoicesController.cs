using HotelRental.Application.Billing;
using HotelRental.Application.Invoices;
using HotelRental.Application.Security;
using HotelRental.Contracts.Billing;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Invoices;
using HotelRental.Domain.Scheduling;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelRental.Api.Controllers;

[ApiController]
[Route("api/v1/invoices")]
[Authorize(Policy = Permissions.InvoicesView)]
public sealed class InvoicesController(IInvoiceService invoices, IInvoicePdfService pdfs) : ControllerBase
{
    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> Pdf(Guid id, [FromQuery] bool download, CancellationToken cancellationToken)
    {
        var pdf = await pdfs.GetPdfAsync(id, cancellationToken);
        return download ? File(pdf.Content, pdf.ContentType, pdf.FileName) : File(pdf.Content, pdf.ContentType);
    }

    [HttpPost("{id:guid}/pdf/regenerate")]
    [Authorize(Policy = Permissions.InvoicesManage)]
    public async Task<IActionResult> RegeneratePdf(Guid id, CancellationToken cancellationToken)
    {
        await pdfs.RegenerateAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet]
    public Task<PagedResult<InvoiceSummaryResponse>> Search([FromQuery] InvoiceQuery query, CancellationToken cancellationToken) =>
        invoices.SearchAsync(query, cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<InvoiceDetailResponse> Get(Guid id, CancellationToken cancellationToken) => invoices.GetAsync(id, cancellationToken);

    [HttpPost("{id:guid}/approve")]
    [Authorize(Policy = Permissions.InvoicesApprove)]
    public Task<InvoiceDetailResponse> Approve(Guid id, CancellationToken cancellationToken) => invoices.ApproveAsync(id, cancellationToken);

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = Permissions.InvoicesManage)]
    public Task<InvoiceDetailResponse> Cancel(Guid id, CancelInvoiceRequest request, CancellationToken cancellationToken) =>
        invoices.CancelAsync(id, request, cancellationToken);

    [HttpPost("{id:guid}/replace")]
    [Authorize(Policy = Permissions.InvoicesManage)]
    public Task<InvoiceDetailResponse> Replace(Guid id, CancelInvoiceRequest request, CancellationToken cancellationToken) =>
        invoices.ReplaceAsync(id, request, cancellationToken);

    [HttpPost("{id:guid}/payments")]
    [Authorize(Policy = Permissions.InvoicesManage)]
    public Task<InvoiceDetailResponse> RecordPayment(Guid id, RecordPaymentRequest request, CancellationToken cancellationToken) =>
        invoices.RecordPaymentAsync(id, request, cancellationToken);

    [HttpPost("{id:guid}/notes")]
    [Authorize(Policy = Permissions.InvoicesManage)]
    public async Task<ActionResult<InvoiceDetailResponse>> CreateNote(Guid id, CreateNoteRequest request, CancellationToken cancellationToken)
    {
        var note = await invoices.CreateNoteAsync(id, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = note.Summary.Id }, note);
    }
}

[ApiController]
[Route("api/v1/invoice-sequences")]
[Authorize(Policy = Permissions.ConfigurationManage)]
public sealed class InvoiceSequencesController(IInvoiceService invoices) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<InvoiceSequenceResponse>> List([FromQuery] Guid? hotelId, CancellationToken cancellationToken) =>
        invoices.ListSequencesAsync(hotelId, cancellationToken);

    [HttpPut]
    public Task<InvoiceSequenceResponse> Save(InvoiceSequenceRequest request, CancellationToken cancellationToken) =>
        invoices.SaveSequenceAsync(request, cancellationToken);
}

[ApiController]
[Route("api/v1/scheduler")]
[Authorize(Policy = Permissions.SchedulerView)]
public sealed class BillingRunController(IBillingService billing, IExecutionQueryService executions) : ControllerBase
{
    [HttpPost("run/preview")]
    [Authorize(Policy = Permissions.BillingRun)]
    public Task<BillingPreviewResponse> Preview(BillingRunRequest request, CancellationToken cancellationToken) =>
        billing.PreviewAsync(request, cancellationToken);

    [HttpPost("run")]
    [Authorize(Policy = Permissions.BillingRun)]
    public Task<ExecutionResponse> Run(BillingRunRequest request, CancellationToken cancellationToken) =>
        billing.RunAsync(request, TriggerSource.Manual, null, cancellationToken);

    [HttpGet("executions")]
    public Task<PagedResult<ExecutionResponse>> Executions([FromQuery] ExecutionQuery query, CancellationToken cancellationToken) =>
        executions.SearchAsync(query, cancellationToken);

    [HttpGet("executions/{id:guid}")]
    public Task<ExecutionResponse> Execution(Guid id, CancellationToken cancellationToken) => executions.GetAsync(id, cancellationToken);
}
