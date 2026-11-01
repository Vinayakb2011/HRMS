using FluentAssertions;
using HotelRental.Application.Invoices;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Invoices;

namespace HotelRental.Application.Tests;

public sealed class UpiEligibilityTests
{
    [Fact]
    public void EligibleInvoice_GetsEncodedUpiUri()
    {
        var uri = InvoicePdfService.BuildUpiUri(Invoice(88500m), Snapshot());

        uri.Should().Be("upi://pay?pa=grandpalace%40sbi&pn=Grand%20Palace&am=88500.00&cu=INR&tn=RENT%2F2026-27%2F000001");
    }

    [Fact]
    public void HotelWithUpiDisabled_GetsNoQrCode() =>
        InvoicePdfService.BuildUpiUri(Invoice(88500m), Snapshot(hotelUpiEnabled: false)).Should().BeNull();

    [Fact]
    public void BankWithoutQrFlag_GetsNoQrCode() =>
        InvoicePdfService.BuildUpiUri(Invoice(88500m), Snapshot(includeQr: false)).Should().BeNull();

    [Fact]
    public void InvalidUpiId_GetsNoQrCode() =>
        InvoicePdfService.BuildUpiUri(Invoice(88500m), Snapshot(upiId: "not-a-upi-id")).Should().BeNull();

    [Fact]
    public void OverseasTenant_IsNotEligible() =>
        InvoicePdfService.BuildUpiUri(Invoice(88500m), Snapshot(taxStatus: "Overseas")).Should().BeNull();

    [Fact]
    public void ZeroAmount_GetsNoQrCode() => InvoicePdfService.BuildUpiUri(Invoice(0m), Snapshot()).Should().BeNull();

    [Fact]
    public void CreditNote_GetsNoQrCode() =>
        InvoicePdfService.BuildUpiUri(Invoice(5900m, InvoiceCategory.CreditNote), Snapshot()).Should().BeNull();

    internal static Invoice Invoice(decimal total, InvoiceCategory category = InvoiceCategory.MonthlyRental) => new()
    {
        InvoiceNumber = "RENT/2026-27/000001",
        InvoiceCategory = category,
        BillingUnitKey = "RENT",
        FinancialYear = "2026-27",
        PlaceOfSupply = "Maharashtra (27)",
        HotelGstNumberSnapshot = "27AAPFU0939F1ZV",
        HotelPanNumberSnapshot = "AAPFU0939F",
        AmountInWords = IndianCurrency.ToWords(total),
        TotalAmount = total,
        SnapshotJson = "{}",
    };

    internal static InvoiceSnapshot Snapshot(bool hotelUpiEnabled = true, bool includeQr = true, string upiId = "grandpalace@sbi",
        string taxStatus = "Registered") => new(
        new HotelSnapshot(Guid.NewGuid(), "GP", "Grand Palace Hotels Private Limited", "Grand Palace",
            new AddressSnapshot("12 MG Road", null, "Near Camp", "Pune", "Pune", "Maharashtra", "27", "India", "411001"),
            "+91 20 1234 5678", null, "accounts@grandpalace.example", "https://grandpalace.example", "27AAPFU0939F1ZV", "AAPFU0939F",
            null, null, "R. Sharma", null, hotelUpiEnabled, "Late payment attracts interest as per agreement.",
            "Pay by NEFT/RTGS or UPI quoting the invoice number.", "Asia/Kolkata"),
        new TenantSnapshot(Guid.NewGuid(), "SR", "Company", "Sunrise Retail Private Limited", "Sunrise Retail", "Anita Desai",
            new AddressSnapshot("Shop 4, Grand Palace Arcade", null, null, "Pune", null, "Maharashtra", "27", "India", "411001"),
            "+91 98765 43210", "billing@sunrise.example", null, "27AAPFU0939F1ZV", "AAPFU0939F", taxStatus, false),
        new AgreementSnapshot(Guid.NewGuid(), "AG-2024-004", "Ground floor arcade", "G-04", "Ground", 450, 10),
        new BankSnapshot("Main account", "Grand Palace Hotels Private Limited", "State Bank of India", "MG Road", "123456789012",
            "SBIN0001234", "Current", upiId, "Grand Palace", true, includeQr),
        10,
        "Payment is due by day 10 of the billing month.");
}
