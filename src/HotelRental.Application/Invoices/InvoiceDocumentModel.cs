using HotelRental.Domain.Invoices;

namespace HotelRental.Application.Invoices;

public sealed record InvoiceDocumentLine(
    int Number, string Description, string? SacCode, decimal Quantity, string Unit, decimal Rate, decimal TaxableAmount,
    decimal CgstRate, decimal CgstAmount, decimal SgstRate, decimal SgstAmount, decimal IgstRate, decimal IgstAmount, decimal TotalAmount);

public sealed record InvoiceDocumentModel
{
    public const string ReconciliationNotice = "Payment confirmation remains subject to bank reconciliation.";

    public required string Title { get; init; }
    public required string CategoryLabel { get; init; }
    public required string InvoiceNumber { get; init; }
    public required DateOnly InvoiceDate { get; init; }
    public required string BillingMonthLabel { get; init; }
    public required DateOnly PeriodStart { get; init; }
    public required DateOnly PeriodEnd { get; init; }
    public required DateOnly DueDate { get; init; }
    public required string PlaceOfSupply { get; init; }
    public required string TaxMode { get; init; }
    public required InvoiceSnapshot Snapshot { get; init; }
    public required IReadOnlyList<InvoiceDocumentLine> Lines { get; init; }
    public required decimal TaxableAmount { get; init; }
    public required decimal CgstAmount { get; init; }
    public required decimal SgstAmount { get; init; }
    public required decimal IgstAmount { get; init; }
    public required decimal RoundingAdjustment { get; init; }
    public required decimal TotalAmount { get; init; }
    public required string AmountInWords { get; init; }
    public string? OriginalInvoiceNumber { get; init; }
    public string? StatusStamp { get; init; }
    public byte[]? LogoImage { get; init; }
    public byte[]? SignatureImage { get; init; }
    public byte[]? UpiQrCode { get; init; }
    public string? UpiId { get; init; }
}

public interface IInvoiceDocumentRenderer
{
    byte[] Render(InvoiceDocumentModel model);
}

public interface IQrCodeGenerator
{
    byte[] GeneratePng(string payload);
}
