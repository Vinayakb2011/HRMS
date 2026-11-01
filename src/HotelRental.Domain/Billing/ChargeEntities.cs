using HotelRental.Domain.Common;
using HotelRental.Domain.Tenants;

namespace HotelRental.Domain.Billing;

public enum CalculationMethod
{
    FixedMonthlyAmount,
    AreaBased,
    MeterBased,
    ManualMonthlyAmount,

    /// <summary>Reserved for future use; configurations using it are rejected.</summary>
    FormulaBased,
}

public enum InvoiceMode
{
    SeparateInvoice,
    ConsolidatedInvoice,
}

public enum BillingFrequency
{
    Monthly = 1,
    Quarterly = 3,
    HalfYearly = 6,
    Yearly = 12,
}

public enum InvoiceCategory
{
    MonthlyRental,
    MaintenanceCharges,
    WaterCharges,
    TowerRental,
    ElectricityCharges,
    OtherCharges,
    Consolidated,
    DebitNote,
    CreditNote,
}

public sealed class ChargeType : MasterEntity
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public CalculationMethod CalculationMethod { get; set; }
    public InvoiceMode InvoiceMode { get; set; } = InvoiceMode.SeparateInvoice;

    /// <summary>Invoice category (and therefore number sequence) used for separate invoices.</summary>
    public InvoiceCategory InvoiceCategory { get; set; } = InvoiceCategory.OtherCharges;

    public bool TaxApplicable { get; set; } = true;
    public decimal DefaultCgstRate { get; set; } = 9m;
    public decimal DefaultSgstRate { get; set; } = 9m;
    public decimal DefaultIgstRate { get; set; } = 18m;
    public string? SacCode { get; set; }
    public bool RequiresMonthlyManualEntry { get; set; }
    public int DisplayOrder { get; set; }

    /// <summary>Seeded charge types keep their code and calculation method.</summary>
    public bool IsSystem { get; set; }
}

public sealed class TenantChargeConfiguration : MasterEntity
{
    public Guid RentalAgreementId { get; set; }
    public RentalAgreement? RentalAgreement { get; set; }
    public Guid ChargeTypeId { get; set; }
    public ChargeType? ChargeType { get; set; }
    public BillingFrequency BillingFrequency { get; set; } = BillingFrequency.Monthly;
    public decimal? FixedAmount { get; set; }
    public decimal? RatePerSquareFoot { get; set; }
    public decimal? AreaInSquareFeet { get; set; }
    public decimal? MinimumCharge { get; set; }
    public bool TaxApplicable { get; set; } = true;
    public decimal CgstRate { get; set; }
    public decimal SgstRate { get; set; }
    public decimal IgstRate { get; set; }
    public InvoiceMode InvoiceMode { get; set; } = InvoiceMode.SeparateInvoice;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsAutoBillEnabled { get; set; } = true;
    public string? LineDescription { get; set; }

    public bool IsEffectiveFor(DateOnly periodStart, DateOnly periodEnd) =>
        EffectiveFrom <= periodEnd && (EffectiveTo is null || EffectiveTo >= periodStart);

    public bool Overlaps(DateOnly from, DateOnly? to) =>
        EffectiveFrom <= (to ?? DateOnly.MaxValue) && from <= (EffectiveTo ?? DateOnly.MaxValue);

    /// <summary>Whether a non-monthly charge falls due in the given billing month.</summary>
    public bool IsDueIn(int year, int month)
    {
        var monthsSinceStart = (year - EffectiveFrom.Year) * 12 + month - EffectiveFrom.Month;
        return monthsSinceStart >= 0 && monthsSinceStart % (int)BillingFrequency == 0;
    }

    public TaxRates Rates => new(CgstRate, SgstRate, IgstRate);
}

public sealed record ChargeQuantity(decimal Quantity, string Unit, decimal Rate, decimal TaxableAmount);

public static class ChargeCalculator
{
    /// <summary>Computes the taxable amount for fixed and area-based charges.</summary>
    public static ChargeQuantity Calculate(TenantChargeConfiguration configuration, CalculationMethod method, decimal agreementArea)
    {
        var quantity = method switch
        {
            CalculationMethod.FixedMonthlyAmount =>
                new ChargeQuantity(1, "Month", Money.Round(Required(configuration.FixedAmount, "fixed amount")),
                    Money.Round(Required(configuration.FixedAmount, "fixed amount"))),
            CalculationMethod.AreaBased => AreaBased(configuration, agreementArea),
            _ => throw new BusinessRuleException($"{method} charges are calculated from monthly entries, not from the configuration."),
        };

        return configuration.MinimumCharge is { } minimum && quantity.TaxableAmount < minimum
            ? quantity with { TaxableAmount = Money.Round(minimum) }
            : quantity;
    }

    private static ChargeQuantity AreaBased(TenantChargeConfiguration configuration, decimal agreementArea)
    {
        var area = configuration.AreaInSquareFeet ?? agreementArea;
        if (area <= 0)
        {
            throw new BusinessRuleException("Area-based charges need an area in square feet.");
        }

        var rate = Required(configuration.RatePerSquareFoot, "rate per square foot");
        return new ChargeQuantity(area, "Sq.ft", rate, Money.Round(area * rate));
    }

    private static decimal Required(decimal? value, string name) =>
        value ?? throw new BusinessRuleException($"The charge configuration has no {name}.");
}
