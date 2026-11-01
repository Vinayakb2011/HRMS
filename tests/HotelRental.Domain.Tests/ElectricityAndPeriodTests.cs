using FluentAssertions;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Common;
using HotelRental.Domain.Electricity;

namespace HotelRental.Domain.Tests;

public sealed class ElectricityEntryTests
{
    [Fact]
    public void MeterReadings_WithRate_CalculateUnitsAndAmount()
    {
        var entry = new ElectricityEntry();

        entry.ApplyAmounts(previousReading: 1200.5m, currentReading: 1650.5m, unitsConsumed: null, ratePerUnit: 9.25m, fixedCharge: 350m,
            manualTaxableAmount: null);

        entry.UnitsConsumed.Should().Be(450m);
        entry.ManualTaxableAmount.Should().Be(4512.50m);
    }

    [Fact]
    public void ManualAmount_IsUsedWhenNoRateIsGiven()
    {
        var entry = new ElectricityEntry();

        entry.ApplyAmounts(null, null, null, null, null, manualTaxableAmount: 12345.678m);

        entry.ManualTaxableAmount.Should().Be(12345.68m);
    }

    [Fact]
    public void MissingAmount_IsNeverInvented()
    {
        var act = () => new ElectricityEntry().ApplyAmounts(100m, 200m, null, null, null, null);

        act.Should().Throw<BusinessRuleException>();
    }

    [Fact]
    public void DecreasingMeterReading_IsRejected()
    {
        var act = () => new ElectricityEntry().ApplyAmounts(500m, 400m, null, 8m, null, null);

        act.Should().Throw<BusinessRuleException>().WithMessage("*lower than the previous*");
    }
}

public sealed class BillingPeriodTests
{
    [Theory]
    [InlineData(2026, 10, 1, "2026-27")]
    [InlineData(2027, 3, 31, "2026-27")]
    [InlineData(2027, 4, 1, "2027-28")]
    [InlineData(2099, 12, 1, "2099-00")]
    public void FinancialYear_StartsInApril(int year, int month, int day, string expected) =>
        BillingPeriod.FinancialYear(new DateOnly(year, month, day)).Should().Be(expected);

    [Fact]
    public void Period_CoversWholeMonth()
    {
        BillingPeriod.For(2028, 2).Should().Be((new DateOnly(2028, 2, 1), new DateOnly(2028, 2, 29)));
    }
}
