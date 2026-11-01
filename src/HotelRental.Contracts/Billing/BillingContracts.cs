namespace HotelRental.Contracts.Billing;

public sealed record BillingRunRequest
{
    public int BillingYear { get; init; }
    public int BillingMonth { get; init; }
    public Guid? HotelId { get; init; }
    public Guid? TenantId { get; init; }
    public Guid? RentalAgreementId { get; init; }
}

public sealed record BillingPreviewLine(
    string Description, decimal Quantity, string Unit, decimal Rate, decimal TaxableAmount, decimal CgstAmount, decimal SgstAmount,
    decimal IgstAmount, decimal TotalAmount);

/// <summary>Status values: Ready, AlreadyInvoiced, Skipped, Held, Error.</summary>
public sealed record BillingPreviewItem
{
    public Guid HotelId { get; init; }
    public string HotelName { get; init; } = string.Empty;
    public Guid TenantId { get; init; }
    public string TenantName { get; init; } = string.Empty;
    public Guid RentalAgreementId { get; init; }
    public string AgreementNumber { get; init; } = string.Empty;
    public string InvoiceCategory { get; init; } = string.Empty;
    public string ChargeDescription { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? Message { get; init; }
    public string? ExistingInvoiceNumber { get; init; }
    public string TaxMode { get; init; } = string.Empty;
    public decimal TaxableAmount { get; init; }
    public decimal TaxAmount { get; init; }
    public decimal TotalAmount { get; init; }
    public IReadOnlyList<BillingPreviewLine> Lines { get; init; } = [];
}

public sealed record BillingPreviewResponse
{
    public int BillingYear { get; init; }
    public int BillingMonth { get; init; }
    public int ReadyCount { get; init; }
    public int AlreadyInvoicedCount { get; init; }
    public int SkippedCount { get; init; }
    public int HeldCount { get; init; }
    public int ErrorCount { get; init; }
    public decimal TotalTaxableAmount { get; init; }
    public decimal TotalTaxAmount { get; init; }
    public decimal TotalAmount { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = [];
    public IReadOnlyList<BillingPreviewItem> Items { get; init; } = [];
}

public sealed record ExecutionItemResponse(
    Guid Id, Guid? HotelId, Guid? TenantId, string? TenantName, Guid? RentalAgreementId, string? AgreementNumber, string? ChargeDescription,
    string Status, Guid? InvoiceId, string? InvoiceNumber, string? Message, DateTimeOffset CreatedAt);

public sealed record ExecutionResponse
{
    public Guid Id { get; init; }
    public string JobName { get; init; } = string.Empty;
    public DateTimeOffset? ScheduledFireTime { get; init; }
    public DateTimeOffset ActualStartTime { get; init; }
    public DateTimeOffset? CompletionTime { get; init; }
    public int? BillingYear { get; init; }
    public int? BillingMonth { get; init; }
    public Guid? HotelId { get; init; }
    public string Status { get; init; } = string.Empty;
    public int TotalTenants { get; init; }
    public int SuccessfulTenants { get; init; }
    public int FailedTenants { get; init; }
    public int SkippedTenants { get; init; }
    public int TotalInvoices { get; init; }
    public int TotalEmails { get; init; }
    public string? ErrorSummary { get; init; }
    public string TriggeredBy { get; init; } = string.Empty;
    public Guid? TriggeredByUserId { get; init; }
    public string? TriggeredByUserName { get; init; }
    public IReadOnlyList<ExecutionItemResponse>? Items { get; init; }
}
