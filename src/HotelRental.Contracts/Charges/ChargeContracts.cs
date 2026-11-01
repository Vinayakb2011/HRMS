namespace HotelRental.Contracts.Charges;

public sealed record ChargeTypeRequest
{
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string CalculationMethod { get; init; } = "FixedMonthlyAmount";
    public string InvoiceMode { get; init; } = "SeparateInvoice";
    public string InvoiceCategory { get; init; } = "OtherCharges";
    public bool TaxApplicable { get; init; } = true;
    public decimal DefaultCgstRate { get; init; } = 9m;
    public decimal DefaultSgstRate { get; init; } = 9m;
    public decimal DefaultIgstRate { get; init; } = 18m;
    public string? SacCode { get; init; }
    public bool RequiresMonthlyManualEntry { get; init; }
    public int DisplayOrder { get; init; }
    public uint RowVersion { get; init; }
}

public sealed record ChargeTypeResponse
{
    public Guid Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string CalculationMethod { get; init; } = string.Empty;
    public string InvoiceMode { get; init; } = string.Empty;
    public string InvoiceCategory { get; init; } = string.Empty;
    public bool TaxApplicable { get; init; }
    public decimal DefaultCgstRate { get; init; }
    public decimal DefaultSgstRate { get; init; }
    public decimal DefaultIgstRate { get; init; }
    public string? SacCode { get; init; }
    public bool RequiresMonthlyManualEntry { get; init; }
    public int DisplayOrder { get; init; }
    public bool IsSystem { get; init; }
    public bool IsActive { get; init; }
    public uint RowVersion { get; init; }
}

public sealed record ChargeConfigurationRequest
{
    public Guid RentalAgreementId { get; init; }
    public Guid ChargeTypeId { get; init; }
    public string BillingFrequency { get; init; } = "Monthly";
    public decimal? FixedAmount { get; init; }
    public decimal? RatePerSquareFoot { get; init; }
    public decimal? AreaInSquareFeet { get; init; }
    public decimal? MinimumCharge { get; init; }
    public bool TaxApplicable { get; init; } = true;
    public decimal CgstRate { get; init; }
    public decimal SgstRate { get; init; }
    public decimal IgstRate { get; init; }
    public string InvoiceMode { get; init; } = "SeparateInvoice";
    public DateOnly EffectiveFrom { get; init; }
    public DateOnly? EffectiveTo { get; init; }
    public bool IsAutoBillEnabled { get; init; } = true;
    public string? LineDescription { get; init; }
    public uint RowVersion { get; init; }
}

public sealed record ChargeConfigurationResponse
{
    public Guid Id { get; init; }
    public Guid RentalAgreementId { get; init; }
    public string AgreementNumber { get; init; } = string.Empty;
    public Guid ChargeTypeId { get; init; }
    public string ChargeTypeCode { get; init; } = string.Empty;
    public string ChargeTypeName { get; init; } = string.Empty;
    public string CalculationMethod { get; init; } = string.Empty;
    public string BillingFrequency { get; init; } = string.Empty;
    public decimal? FixedAmount { get; init; }
    public decimal? RatePerSquareFoot { get; init; }
    public decimal? AreaInSquareFeet { get; init; }
    public decimal? MinimumCharge { get; init; }
    public bool TaxApplicable { get; init; }
    public decimal CgstRate { get; init; }
    public decimal SgstRate { get; init; }
    public decimal IgstRate { get; init; }
    public string InvoiceMode { get; init; } = string.Empty;
    public DateOnly EffectiveFrom { get; init; }
    public DateOnly? EffectiveTo { get; init; }
    public bool IsAutoBillEnabled { get; init; }
    public string? LineDescription { get; init; }
    public bool IsActive { get; init; }
    public uint RowVersion { get; init; }
}

public sealed record ChargePreviewResponse
{
    public string TaxMode { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public string Unit { get; init; } = string.Empty;
    public decimal Rate { get; init; }
    public decimal TaxableAmount { get; init; }
    public decimal CgstRate { get; init; }
    public decimal CgstAmount { get; init; }
    public decimal SgstRate { get; init; }
    public decimal SgstAmount { get; init; }
    public decimal IgstRate { get; init; }
    public decimal IgstAmount { get; init; }
    public decimal TotalAmount { get; init; }
    public string? Note { get; init; }
}
