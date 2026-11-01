using FluentAssertions;
using HotelRental.Application.Invoices;
using HotelRental.Domain.Billing;
using HotelRental.Infrastructure.Documents;

namespace HotelRental.Application.Tests;

public sealed class InvoiceDocumentRenderingTests
{
    static InvoiceDocumentRenderingTests() => QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

    [Theory]
    [InlineData("IntraState")]
    [InlineData("InterState")]
    public void Render_ProducesAValidPdf(string taxMode)
    {
        var bytes = new QuestPdfInvoiceRenderer().Render(SampleModel(taxMode, new QrCodeGenerator().GeneratePng("upi://pay?pa=a%40okaxis")));

        bytes.Length.Should().BeGreaterThan(2000);
        System.Text.Encoding.ASCII.GetString(bytes, 0, 5).Should().Be("%PDF-");

        // Set HRMS_SAMPLE_PDF_DIR to keep the rendered samples for visual review.
        if (Environment.GetEnvironmentVariable("HRMS_SAMPLE_PDF_DIR") is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, $"sample-invoice-{taxMode}.pdf"), bytes);
        }
    }

    [Fact]
    public void QrCode_IsAPngImage()
    {
        var png = new QrCodeGenerator().GeneratePng("upi://pay?pa=grandpalace%40sbi&pn=Grand%20Palace&am=88500.00&cu=INR&tn=RENT%2F2026-27%2F000001");

        png.Take(8).Should().Equal(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A);
    }

    internal static InvoiceDocumentModel SampleModel(string taxMode = "IntraState", byte[]? qr = null)
    {
        var interState = taxMode == "InterState";
        var gst = new TaxRates(9, 9, 18);
        var rent = TaxCalculator.Calculate(75000m, true, interState, gst);
        var maintenance = TaxCalculator.Calculate(5625m, true, interState, gst);
        var taxable = rent.TaxableAmount + maintenance.TaxableAmount;
        var (total, adjustment) = Money.RoundToRupee(rent.TotalAmount + maintenance.TotalAmount);
        return new InvoiceDocumentModel
        {
            Title = "Tax Invoice",
            CategoryLabel = "Monthly Rental Invoice",
            InvoiceNumber = "RENT/2026-27/000001",
            InvoiceDate = new DateOnly(2026, 11, 1),
            BillingMonthLabel = "November 2026",
            PeriodStart = new DateOnly(2026, 11, 1),
            PeriodEnd = new DateOnly(2026, 11, 30),
            DueDate = new DateOnly(2026, 11, 10),
            PlaceOfSupply = "Maharashtra (27)",
            TaxMode = taxMode,
            Snapshot = UpiEligibilityTests.Snapshot(),
            Lines =
            [
                new(1, "Monthly Rental for November 2026", "997212", 1, "Month", 75000m, rent.TaxableAmount, rent.CgstRate, rent.CgstAmount,
                    rent.SgstRate, rent.SgstAmount, rent.IgstRate, rent.IgstAmount, rent.TotalAmount),
                new(2, "Maintenance Charges for November 2026", null, 450, "Sq.ft", 12.5m, maintenance.TaxableAmount, maintenance.CgstRate,
                    maintenance.CgstAmount, maintenance.SgstRate, maintenance.SgstAmount, maintenance.IgstRate, maintenance.IgstAmount,
                    maintenance.TotalAmount),
            ],
            TaxableAmount = taxable,
            CgstAmount = rent.CgstAmount + maintenance.CgstAmount,
            SgstAmount = rent.SgstAmount + maintenance.SgstAmount,
            IgstAmount = rent.IgstAmount + maintenance.IgstAmount,
            RoundingAdjustment = adjustment,
            TotalAmount = total,
            AmountInWords = IndianCurrency.ToWords(total),
            UpiQrCode = qr,
            UpiId = qr is null ? null : "grandpalace@sbi",
        };
    }
}
