using HotelRental.Contracts.Common;

namespace HotelRental.Contracts.Invoices;

public sealed record InvoiceSummaryResponse
{
    public Guid Id { get; init; }
    public string InvoiceNumber { get; init; } = string.Empty;
    public string InvoiceCategory { get; init; } = string.Empty;
    public Guid HotelId { get; init; }
    public string HotelName { get; init; } = string.Empty;
    public Guid TenantId { get; init; }
    public string TenantName { get; init; } = string.Empty;
    public Guid? RentalAgreementId { get; init; }
    public string? AgreementNumber { get; init; }
    public int BillingYear { get; init; }
    public int BillingMonth { get; init; }
    public DateOnly InvoiceDate { get; init; }
    public DateOnly DueDate { get; init; }
    public string TaxMode { get; init; } = string.Empty;
    public decimal TaxableAmount { get; init; }
    public decimal TaxAmount { get; init; }
    public decimal TotalAmount { get; init; }
    public decimal AmountPaid { get; init; }
    public decimal BalanceAmount { get; init; }
    public string InvoiceStatus { get; init; } = string.Empty;
    public bool HasPdf { get; init; }
    public DateTimeOffset? SentAt { get; init; }
    public Guid? SchedulerExecutionId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed record InvoiceLineResponse(
    Guid Id, Guid? ChargeTypeId, string Description, string? SacCode, decimal Quantity, string Unit, decimal Rate, decimal TaxableAmount,
    decimal CgstRate, decimal CgstAmount, decimal SgstRate, decimal SgstAmount, decimal IgstRate, decimal IgstAmount, decimal TotalAmount,
    int DisplayOrder);

public sealed record InvoicePaymentResponse(
    Guid Id, DateOnly PaymentDate, decimal Amount, string PaymentMode, string? Reference, string? Remarks, DateTimeOffset CreatedAt, string? CreatedBy);

public sealed record InvoiceDetailResponse
{
    public InvoiceSummaryResponse Summary { get; init; } = new();
    public string FinancialYear { get; init; } = string.Empty;
    public DateOnly BillingPeriodStart { get; init; }
    public DateOnly BillingPeriodEnd { get; init; }
    public string PlaceOfSupply { get; init; } = string.Empty;
    public string HotelGstNumber { get; init; } = string.Empty;
    public string HotelPanNumber { get; init; } = string.Empty;
    public string? TenantGstNumber { get; init; }
    public string? TenantPanNumber { get; init; }
    public decimal CgstAmount { get; init; }
    public decimal SgstAmount { get; init; }
    public decimal IgstAmount { get; init; }
    public decimal RoundingAdjustment { get; init; }
    public decimal CreditsApplied { get; init; }
    public string AmountInWords { get; init; } = string.Empty;
    public string? ApprovedBy { get; init; }
    public DateTimeOffset? ApprovedAt { get; init; }
    public DateTimeOffset? CancelledAt { get; init; }
    public string? CancelledBy { get; init; }
    public string? CancellationReason { get; init; }
    public Guid? ReplacesInvoiceId { get; init; }
    public Guid? ReplacedByInvoiceId { get; init; }
    public Guid? OriginalInvoiceId { get; init; }
    public string? PdfChecksum { get; init; }
    public string SnapshotJson { get; init; } = string.Empty;
    public IReadOnlyList<InvoiceLineResponse> Lines { get; init; } = [];
    public IReadOnlyList<InvoicePaymentResponse> Payments { get; init; } = [];
    public IReadOnlyList<InvoiceSummaryResponse> RelatedNotes { get; init; } = [];
}

public sealed class InvoiceQuery : PageQuery
{
    public Guid? HotelId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? RentalAgreementId { get; set; }
    public string? InvoiceCategory { get; set; }
    public string? InvoiceStatus { get; set; }
    public int? BillingYear { get; set; }
    public int? BillingMonth { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    public Guid? SchedulerExecutionId { get; set; }
    public bool? OutstandingOnly { get; set; }
}

public sealed record CancelInvoiceRequest(string Reason);

public sealed record RecordPaymentRequest
{
    public DateOnly PaymentDate { get; init; }
    public decimal Amount { get; init; }
    public string PaymentMode { get; init; } = "BankTransfer";
    public string? Reference { get; init; }
    public string? Remarks { get; init; }
}

public sealed record NoteLineRequest
{
    public string Description { get; init; } = string.Empty;
    public decimal TaxableAmount { get; init; }

    /// <summary>GST rate in percent; split equally into CGST and SGST for intra-state invoices.</summary>
    public decimal GstRate { get; init; } = 18m;
}

public sealed record CreateNoteRequest
{
    /// <summary>"CreditNote" or "DebitNote".</summary>
    public string Category { get; init; } = "CreditNote";

    public string Reason { get; init; } = string.Empty;
    public IReadOnlyList<NoteLineRequest> Lines { get; init; } = [];
}

public sealed record InvoiceSequenceResponse(
    Guid Id, Guid HotelId, string HotelName, string InvoiceCategory, string Prefix, string FinancialYear, long NextNumber, int PaddingLength,
    string Separator, bool IsActive, string NextInvoiceNumberPreview, uint RowVersion);

public sealed record InvoiceSequenceRequest
{
    public Guid HotelId { get; init; }
    public string InvoiceCategory { get; init; } = string.Empty;
    public string FinancialYear { get; init; } = string.Empty;
    public string Prefix { get; init; } = string.Empty;
    public long NextNumber { get; init; } = 1;
    public int PaddingLength { get; init; } = 6;
    public string Separator { get; init; } = "/";
    public uint RowVersion { get; init; }
}
