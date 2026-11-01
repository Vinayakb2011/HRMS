using FluentAssertions;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Common;

namespace HotelRental.Domain.Tests;

public sealed class TaxCalculatorTests
{
    private static readonly TaxRates Gst18 = new(9m, 9m, 18m);

    [Fact]
    public void FixedMonthlyRent_IntraState_AppliesCgstAndSgst()
    {
        var amounts = TaxCalculator.Calculate(75000m, taxApplicable: true, isIgstApplicable: false, Gst18);

        amounts.Should().Be(new LineAmounts(75000m, 9m, 6750m, 9m, 6750m, 0m, 0m, 88500m));
    }

    [Fact]
    public void InterState_AppliesOnlyIgst()
    {
        var amounts = TaxCalculator.Calculate(75000m, taxApplicable: true, isIgstApplicable: true, Gst18);

        amounts.IgstAmount.Should().Be(13500m);
        amounts.CgstAmount.Should().Be(0m);
        amounts.SgstAmount.Should().Be(0m);
        amounts.CgstRate.Should().Be(0m);
        amounts.TotalAmount.Should().Be(88500m);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IgstAndCgstSgst_AreNeverAppliedTogether(bool igst)
    {
        var amounts = TaxCalculator.Calculate(12345.67m, true, igst, Gst18);

        (amounts.IgstAmount > 0 && (amounts.CgstAmount > 0 || amounts.SgstAmount > 0)).Should().BeFalse();
    }

    [Fact]
    public void NonTaxableCharge_HasNoTax()
    {
        TaxCalculator.Calculate(500m, taxApplicable: false, isIgstApplicable: false, Gst18).TotalAmount.Should().Be(500m);
    }

    [Fact]
    public void TaxIsRoundedHalfAwayFromZero_PerComponent()
    {
        // 1234.55 * 9% = 111.1095 -> 111.11 for each of CGST and SGST.
        var amounts = TaxCalculator.Calculate(1234.55m, true, false, Gst18);

        amounts.CgstAmount.Should().Be(111.11m);
        amounts.SgstAmount.Should().Be(111.11m);
        amounts.TotalAmount.Should().Be(1456.77m);
    }

    [Theory]
    [InlineData(1456.77, 1457, 0.23)]
    [InlineData(1456.49, 1456, -0.49)]
    [InlineData(1456.50, 1457, 0.50)]
    public void InvoiceTotal_RoundsToNearestRupee_WithAdjustment(decimal total, decimal expectedTotal, decimal expectedAdjustment)
    {
        var (rounded, adjustment) = Money.RoundToRupee(total);

        rounded.Should().Be(expectedTotal);
        adjustment.Should().Be(expectedAdjustment);
    }
}

public sealed class ChargeCalculatorTests
{
    [Fact]
    public void AreaBasedMaintenance_MultipliesAreaByRate()
    {
        var configuration = new TenantChargeConfiguration { RatePerSquareFoot = 12.5m };

        var quantity = ChargeCalculator.Calculate(configuration, CalculationMethod.AreaBased, agreementArea: 450m);

        quantity.Should().Be(new ChargeQuantity(450m, "Sq.ft", 12.5m, 5625m));
    }

    [Fact]
    public void AreaBased_PrefersConfigurationArea_OverAgreementArea()
    {
        var configuration = new TenantChargeConfiguration { RatePerSquareFoot = 10m, AreaInSquareFeet = 300m };

        ChargeCalculator.Calculate(configuration, CalculationMethod.AreaBased, 450m).TaxableAmount.Should().Be(3000m);
    }

    [Fact]
    public void MinimumCharge_AppliesWhenCalculatedAmountIsLower()
    {
        var configuration = new TenantChargeConfiguration { RatePerSquareFoot = 2m, MinimumCharge = 1500m };

        ChargeCalculator.Calculate(configuration, CalculationMethod.AreaBased, 450m).TaxableAmount.Should().Be(1500m);
    }

    [Fact]
    public void FixedAmount_IsUsedAsTaxableAmount()
    {
        var configuration = new TenantChargeConfiguration { FixedAmount = 75000m };

        ChargeCalculator.Calculate(configuration, CalculationMethod.FixedMonthlyAmount, 0m).TaxableAmount.Should().Be(75000m);
    }

    [Fact]
    public void ManualCharges_CannotBeCalculatedFromConfiguration()
    {
        var act = () => ChargeCalculator.Calculate(new TenantChargeConfiguration(), CalculationMethod.ManualMonthlyAmount, 0m);
        act.Should().Throw<BusinessRuleException>();
    }

    [Theory]
    [InlineData(BillingFrequency.Monthly, 2026, 12, true)]
    [InlineData(BillingFrequency.Quarterly, 2027, 1, true)]
    [InlineData(BillingFrequency.Quarterly, 2026, 12, false)]
    [InlineData(BillingFrequency.Yearly, 2027, 10, true)]
    [InlineData(BillingFrequency.Monthly, 2026, 9, false)]
    public void BillingFrequency_DeterminesDueMonths(BillingFrequency frequency, int year, int month, bool expected)
    {
        var configuration = new TenantChargeConfiguration { BillingFrequency = frequency, EffectiveFrom = new DateOnly(2026, 10, 1) };

        configuration.IsDueIn(year, month).Should().Be(expected);
    }
}
