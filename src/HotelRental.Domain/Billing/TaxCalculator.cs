namespace HotelRental.Domain.Billing;

/// <summary>
/// Rounding policy: every line amount and tax amount is rounded to 2 decimals (half away from zero);
/// the invoice total is rounded to the nearest rupee and the difference is recorded as a rounding adjustment.
/// </summary>
public static class Money
{
    public static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static (decimal RoundedTotal, decimal Adjustment) RoundToRupee(decimal total)
    {
        var rounded = decimal.Round(total, 0, MidpointRounding.AwayFromZero);
        return (rounded, rounded - total);
    }
}

public enum TaxMode
{
    IntraState,
    InterState,
    NotApplicable,
}

public sealed record TaxRates(decimal Cgst, decimal Sgst, decimal Igst);

public sealed record LineAmounts(
    decimal TaxableAmount,
    decimal CgstRate,
    decimal CgstAmount,
    decimal SgstRate,
    decimal SgstAmount,
    decimal IgstRate,
    decimal IgstAmount,
    decimal TotalAmount)
{
    public decimal TaxAmount => CgstAmount + SgstAmount + IgstAmount;
}

public static class TaxCalculator
{
    /// <summary>Applies either CGST + SGST (intra-state) or IGST (inter-state), never both.</summary>
    public static LineAmounts Calculate(decimal taxableAmount, bool taxApplicable, bool isIgstApplicable, TaxRates rates)
    {
        var taxable = Money.Round(taxableAmount);
        if (!taxApplicable)
        {
            return new LineAmounts(taxable, 0, 0, 0, 0, 0, 0, taxable);
        }

        if (isIgstApplicable)
        {
            var igst = Money.Round(taxable * rates.Igst / 100m);
            return new LineAmounts(taxable, 0, 0, 0, 0, rates.Igst, igst, taxable + igst);
        }

        var cgst = Money.Round(taxable * rates.Cgst / 100m);
        var sgst = Money.Round(taxable * rates.Sgst / 100m);
        return new LineAmounts(taxable, rates.Cgst, cgst, rates.Sgst, sgst, 0, 0, taxable + cgst + sgst);
    }

    public static TaxMode ModeFor(bool taxApplicable, bool isIgstApplicable) =>
        !taxApplicable ? TaxMode.NotApplicable : isIgstApplicable ? TaxMode.InterState : TaxMode.IntraState;
}
