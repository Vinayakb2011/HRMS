using System.Globalization;
using System.Security.Cryptography;
using HotelRental.Application.Abstractions;
using HotelRental.Application.Auditing;
using HotelRental.Domain.Auditing;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Common;
using HotelRental.Domain.Documents;
using HotelRental.Domain.Invoices;
using HotelRental.Domain.Payments;
using HotelRental.Domain.Validation;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Invoices;

public interface IInvoicePdfService
{
    Task<DocumentContent> GetPdfAsync(Guid invoiceId, CancellationToken cancellationToken);
    Task RegenerateAsync(Guid invoiceId, CancellationToken cancellationToken);
}

internal sealed class InvoicePdfService(
    IApplicationDbContext db,
    IDocumentStorage storage,
    IInvoiceDocumentRenderer renderer,
    IQrCodeGenerator qrCodeGenerator,
    IAuditService auditService,
    TimeProvider timeProvider) : IInvoicePdfService, IInvoiceGeneratedHandler
{
    public int Order => 10;

    public Task OnGeneratedAsync(Guid invoiceId, CancellationToken cancellationToken) => GenerateAsync(invoiceId, cancellationToken);

    public async Task<DocumentContent> GetPdfAsync(Guid invoiceId, CancellationToken cancellationToken)
    {
        var invoice = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken)
                      ?? throw new NotFoundException(nameof(Invoice), invoiceId);
        if (invoice.PdfFilePath is null)
        {
            await GenerateAsync(invoiceId, cancellationToken);
            invoice = await db.Invoices.AsNoTracking().FirstAsync(i => i.Id == invoiceId, cancellationToken);
        }

        var content = storage.Open(invoice.PdfFilePath!, FileName(invoice));
        using var buffer = new MemoryStream();
        await using (content.Content)
        {
            await content.Content.CopyToAsync(buffer, cancellationToken);
        }

        if (!string.Equals(Convert.ToHexString(SHA256.HashData(buffer.ToArray())), invoice.PdfChecksum, StringComparison.OrdinalIgnoreCase))
        {
            throw new ConflictException("The stored PDF failed its integrity check. Regenerate the PDF from the invoice record.");
        }

        return content with { Content = new MemoryStream(buffer.ToArray()) };
    }

    public Task RegenerateAsync(Guid invoiceId, CancellationToken cancellationToken) => GenerateAsync(invoiceId, cancellationToken);

    private async Task GenerateAsync(Guid invoiceId, CancellationToken cancellationToken)
    {
        var invoice = await db.Invoices.Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken)
                      ?? throw new NotFoundException(nameof(Invoice), invoiceId);
        var originalNumber = invoice.OriginalInvoiceId is { } originalId
            ? await db.Invoices.AsNoTracking().Where(i => i.Id == originalId).Select(i => i.InvoiceNumber).FirstOrDefaultAsync(cancellationToken)
            : null;

        var model = BuildModel(invoice, originalNumber);
        var bytes = renderer.Render(model);
        var document = await storage.SaveAsync(new MemoryStream(bytes), FileName(invoice), DocumentCategory.InvoicePdf, nameof(Invoice),
            invoice.Id, cancellationToken);

        invoice.PdfFilePath = document.StorageKey;
        invoice.PdfChecksum = document.Sha256;
        invoice.PdfGeneratedAt = timeProvider.GetUtcNow();
        auditService.Add(new AuditEvent(nameof(Invoice), invoice.Id.ToString(), AuditActions.PdfGeneration,
            NewValues: new { invoice.InvoiceNumber, document.Sha256, document.SizeBytes }));
        await db.SaveChangesAsync(cancellationToken);
    }

    private InvoiceDocumentModel BuildModel(Invoice invoice, string? originalNumber)
    {
        var snapshot = invoice.Snapshot;
        var upiUri = BuildUpiUri(invoice, snapshot);
        var monthLabel = new DateOnly(invoice.BillingYear, invoice.BillingMonth, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        return new InvoiceDocumentModel
        {
            Title = invoice.InvoiceCategory switch
            {
                InvoiceCategory.CreditNote => "Credit Note",
                InvoiceCategory.DebitNote => "Debit Note",
                _ => "Tax Invoice",
            },
            CategoryLabel = CategoryLabel(invoice.InvoiceCategory),
            InvoiceNumber = invoice.InvoiceNumber,
            InvoiceDate = invoice.InvoiceDate,
            BillingMonthLabel = monthLabel,
            PeriodStart = invoice.BillingPeriodStart,
            PeriodEnd = invoice.BillingPeriodEnd,
            DueDate = invoice.DueDate,
            PlaceOfSupply = invoice.PlaceOfSupply,
            TaxMode = invoice.TaxMode.ToString(),
            Snapshot = snapshot,
            Lines = invoice.Lines.OrderBy(l => l.DisplayOrder).Select((l, index) => new InvoiceDocumentLine(index + 1, l.Description, l.SacCode,
                l.Quantity, l.Unit, l.Rate, l.TaxableAmount, l.CgstRate, l.CgstAmount, l.SgstRate, l.SgstAmount, l.IgstRate, l.IgstAmount,
                l.TotalAmount)).ToList(),
            TaxableAmount = invoice.TaxableAmount,
            CgstAmount = invoice.CgstAmount,
            SgstAmount = invoice.SgstAmount,
            IgstAmount = invoice.IgstAmount,
            RoundingAdjustment = invoice.RoundingAdjustment,
            TotalAmount = invoice.TotalAmount,
            AmountInWords = invoice.AmountInWords,
            OriginalInvoiceNumber = originalNumber,
            StatusStamp = invoice.IsVoid ? invoice.InvoiceStatus.ToString().ToUpperInvariant() : null,
            LogoImage = ReadImage(snapshot.Hotel.LogoPath),
            SignatureImage = ReadImage(snapshot.Hotel.SignatureImagePath),
            UpiQrCode = upiUri is null ? null : qrCodeGenerator.GeneratePng(upiUri),
            UpiId = upiUri is null ? null : snapshot.Bank!.UpiId,
        };
    }

    /// <summary>Returns the UPI payment URI only when every eligibility rule is met, otherwise null.</summary>
    public static string? BuildUpiUri(Invoice invoice, InvoiceSnapshot snapshot)
    {
        var bank = snapshot.Bank;
        var tenantEligible = snapshot.Tenant.TaxRegistrationStatus != "Overseas";
        if (!snapshot.Hotel.IsUpiEnabled || !tenantEligible || bank is not { IncludeUpiQrCodeOnInvoice: true } ||
            !IndianIdentifiers.IsValidUpiId(bank.UpiId) || invoice.InvoiceCategory == InvoiceCategory.CreditNote ||
            invoice.TotalAmount <= 0)
        {
            return null;
        }

        return UpiPaymentUri.Build(bank.UpiId!, bank.PaymentPayeeName ?? bank.AccountHolderName, invoice.TotalAmount, invoice.InvoiceNumber);
    }

    public static string CategoryLabel(InvoiceCategory category) => category switch
    {
        InvoiceCategory.MonthlyRental => "Monthly Rental Invoice",
        InvoiceCategory.MaintenanceCharges => "Maintenance Charges Invoice",
        InvoiceCategory.WaterCharges => "Water Charges Invoice",
        InvoiceCategory.TowerRental => "Tower Rental Invoice",
        InvoiceCategory.ElectricityCharges => "Electricity Invoice",
        InvoiceCategory.Consolidated => "Consolidated Invoice",
        InvoiceCategory.CreditNote => "Credit Note",
        InvoiceCategory.DebitNote => "Debit Note",
        _ => "Charges Invoice",
    };

    private byte[]? ReadImage(string? storageKey)
    {
        if (storageKey is null)
        {
            return null;
        }

        try
        {
            var content = storage.Open(storageKey, "image");
            using var stream = content.Content;
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }
        catch (NotFoundException)
        {
            return null;
        }
    }

    private static string FileName(Invoice invoice) => $"{invoice.InvoiceNumber.Replace('/', '-')}.pdf";
}
