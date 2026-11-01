using FluentAssertions;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Invoices;

namespace HotelRental.Domain.Tests;

public sealed class IndianCurrencyTests
{
    [Theory]
    [InlineData(826000, "₹8,26,000.00")]
    [InlineData(0, "₹0.00")]
    [InlineData(999, "₹999.00")]
    [InlineData(1000, "₹1,000.00")]
    [InlineData(100000, "₹1,00,000.00")]
    [InlineData(12345678.9, "₹1,23,45,678.90")]
    [InlineData(-4500.5, "-₹4,500.50")]
    public void Format_UsesIndianDigitGrouping(decimal amount, string expected) => IndianCurrency.Format(amount).Should().Be(expected);

    [Theory]
    [InlineData(826000, "Indian Rupees Eight Lakh Twenty-Six Thousand Only")]
    [InlineData(1, "Indian Rupees One Only")]
    [InlineData(88500, "Indian Rupees Eighty-Eight Thousand Five Hundred Only")]
    [InlineData(10000000, "Indian Rupees One Crore Only")]
    [InlineData(123456789, "Indian Rupees Twelve Crore Thirty-Four Lakh Fifty-Six Thousand Seven Hundred Eighty-Nine Only")]
    [InlineData(1500.75, "Indian Rupees One Thousand Five Hundred and Seventy-Five Paise Only")]
    public void ToWords_UsesLakhAndCrore(decimal amount, string expected) => IndianCurrency.ToWords(amount).Should().Be(expected);
}

public sealed class InvoiceTotalsTests
{
    [Fact]
    public void ApplyTotals_SumsLines_AndRoundsTotalToRupee()
    {
        var gst = new TaxRates(9, 9, 18);
        var invoice = NewInvoice();
        invoice.Lines.Add(InvoiceLine.Create("Maintenance", null, 450, "Sq.ft", 12.55m, TaxCalculator.Calculate(5647.50m, true, false, gst), 1));
        invoice.Lines.Add(InvoiceLine.Create("Water", null, 1, "Month", 1234.55m, TaxCalculator.Calculate(1234.55m, true, false, gst), 2));

        invoice.ApplyTotals();

        invoice.TaxableAmount.Should().Be(6882.05m);
        invoice.CgstAmount.Should().Be(508.28m + 111.11m);
        invoice.SgstAmount.Should().Be(508.28m + 111.11m);
        invoice.IgstAmount.Should().Be(0);
        invoice.TotalAmount.Should().Be(8121m);
        invoice.RoundingAdjustment.Should().Be(0.17m);
        invoice.BalanceAmount.Should().Be(8121m);
        invoice.AmountInWords.Should().Be("Indian Rupees Eight Thousand One Hundred Twenty-One Only");
    }

    [Fact]
    public void Payments_MoveStatusToPartiallyPaidThenPaid()
    {
        var invoice = NewInvoice();
        invoice.Lines.Add(InvoiceLine.Create("Rent", null, 1, "Month", 1000, TaxCalculator.Calculate(1000, false, false, new TaxRates(0, 0, 0)), 1));
        invoice.ApplyTotals();

        invoice.AmountPaid = 400;
        invoice.RecalculateBalance();
        invoice.InvoiceStatus.Should().Be(InvoiceStatus.PartiallyPaid);
        invoice.BalanceAmount.Should().Be(600);

        invoice.AmountPaid = 1000;
        invoice.RecalculateBalance();
        invoice.InvoiceStatus.Should().Be(InvoiceStatus.Paid);
    }

    private static Invoice NewInvoice() => new()
    {
        InvoiceNumber = "RENT/2026-27/000001",
        BillingUnitKey = "RENT",
        FinancialYear = "2026-27",
        PlaceOfSupply = "Maharashtra (27)",
        HotelGstNumberSnapshot = "27AAPFU0939F1ZV",
        HotelPanNumberSnapshot = "AAPFU0939F",
        AmountInWords = string.Empty,
        SnapshotJson = "{}",
    };
}

public sealed class InvoiceSequenceFormatTests
{
    [Theory]
    [InlineData(InvoiceCategory.MonthlyRental, "RENT/2026-27/000001")]
    [InlineData(InvoiceCategory.MaintenanceCharges, "MAINT/2026-27/000001")]
    [InlineData(InvoiceCategory.WaterCharges, "WATER/2026-27/000001")]
    [InlineData(InvoiceCategory.TowerRental, "TOWER/2026-27/000001")]
    [InlineData(InvoiceCategory.ElectricityCharges, "ELEC/2026-27/000001")]
    [InlineData(InvoiceCategory.CreditNote, "CN/2026-27/000001")]
    [InlineData(InvoiceCategory.DebitNote, "DN/2026-27/000001")]
    public void DefaultFormat_MatchesRequiredExamples(InvoiceCategory category, string expected) =>
        InvoiceSequence.Format(InvoiceSequence.DefaultPrefix(category), "/", "2026-27", 1, 6).Should().Be(expected);
}
