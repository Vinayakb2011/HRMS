using HotelRental.Domain.Common;
using HotelRental.Domain.Hotels;

namespace HotelRental.Domain.Tenants;

public enum TenantType
{
    Individual,
    Company,
}

public enum TaxRegistrationStatus
{
    Registered,
    Unregistered,
    Composition,
    SpecialEconomicZone,
    Overseas,
}

public sealed class Tenant : MasterEntity
{
    public required string TenantCode { get; set; }
    public TenantType TenantType { get; set; } = TenantType.Company;
    public required string LegalName { get; set; }
    public required string DisplayName { get; set; }
    public string? ContactPersonName { get; set; }
    public required string BillingAddressLine1 { get; set; }
    public string? BillingAddressLine2 { get; set; }
    public required string City { get; set; }
    public required string State { get; set; }
    public required string StateCode { get; set; }
    public string Country { get; set; } = "India";
    public required string PostalCode { get; set; }
    public required string PrimaryPhone { get; set; }
    public string? AlternatePhone { get; set; }
    public required string PrimaryEmail { get; set; }

    /// <summary>Semicolon-separated list.</summary>
    public string? CcEmailAddresses { get; set; }

    public string? GstNumber { get; set; }
    public string? PanNumber { get; set; }
    public TaxRegistrationStatus TaxRegistrationStatus { get; set; } = TaxRegistrationStatus.Registered;
    public bool IsIgstApplicable { get; set; }
    public bool TdsApplicable { get; set; }
    public decimal? DefaultTdsRate { get; set; }
    public bool ExistingTenantBeforeSystem { get; set; }
    public DateOnly? OriginalRentalStartDate { get; set; }
    public string? MigrationRemarks { get; set; }

    public IReadOnlyList<string> CcEmailList =>
        string.IsNullOrWhiteSpace(CcEmailAddresses)
            ? []
            : CcEmailAddresses.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed class RentalAgreement : MasterEntity
{
    public Guid HotelId { get; set; }
    public Hotel? Hotel { get; set; }
    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }
    public required string AgreementNumber { get; set; }
    public required string RentalLocationName { get; set; }
    public required string ShopOrUnitNumber { get; set; }
    public string? Floor { get; set; }
    public string? UsageDescription { get; set; }
    public decimal AreaInSquareFeet { get; set; }
    public DateOnly AgreementStartDate { get; set; }
    public DateOnly? AgreementEndDate { get; set; }
    public DateOnly BillingStartDate { get; set; }
    public int LockInPeriodMonths { get; set; }
    public int NoticePeriodMonths { get; set; }
    public decimal SecurityDepositAmount { get; set; }
    public decimal AdvancePaymentAmount { get; set; }
    public decimal MonthlyRentAmount { get; set; }
    public int? PaymentDueDay { get; set; }
    public bool InterestApplicable { get; set; }
    public decimal? InterestRate { get; set; }
    public bool RentEscalationApplicable { get; set; }
    public decimal? EscalationPercentage { get; set; }
    public int? EscalationFrequencyMonths { get; set; }
    public DateOnly? NextEscalationDate { get; set; }
    public bool IsAutoInvoiceEnabled { get; set; } = true;

    /// <summary>When false, other agreements may share the same unit.</summary>
    public bool IsUnitExclusive { get; set; } = true;

    public DateOnly? TerminationDate { get; set; }
    public string? TerminationReason { get; set; }
    public string? Remarks { get; set; }
    public string? AgreementDocumentPath { get; set; }
    public string? OverlapOverrideReason { get; set; }
    public Guid? RenewedFromAgreementId { get; set; }

    /// <summary>Last day the agreement is in force, if known.</summary>
    public DateOnly? EffectiveEndDate =>
        (AgreementEndDate, TerminationDate) switch
        {
            ({ } end, { } terminated) => end < terminated ? end : terminated,
            (null, { } terminated) => terminated,
            ({ } end, null) => end,
            _ => null,
        };

    public bool Overlaps(DateOnly start, DateOnly? end) =>
        AgreementStartDate <= (end ?? DateOnly.MaxValue) && start <= (EffectiveEndDate ?? DateOnly.MaxValue);

    public bool IsBillableFor(DateOnly periodStart, DateOnly periodEnd) =>
        IsActive && IsAutoInvoiceEnabled && BillingStartDate <= periodEnd && AgreementStartDate <= periodEnd &&
        (EffectiveEndDate is null || EffectiveEndDate >= periodStart);
}

public sealed class OpeningBalance : MasterEntity
{
    public Guid HotelId { get; set; }
    public Guid TenantId { get; set; }
    public Guid? RentalAgreementId { get; set; }
    public DateOnly AsOfDate { get; set; }

    /// <summary>Positive amounts are receivable from the tenant; negative amounts are advances held.</summary>
    public decimal Amount { get; set; }

    public string? Reference { get; set; }
    public string? Remarks { get; set; }
}
