using HotelRental.Contracts.Common;

namespace HotelRental.Contracts.Tenants;

public sealed record TenantRequest
{
    public string TenantCode { get; init; } = string.Empty;
    public string TenantType { get; init; } = "Company";
    public string LegalName { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string? ContactPersonName { get; init; }
    public string BillingAddressLine1 { get; init; } = string.Empty;
    public string? BillingAddressLine2 { get; init; }
    public string City { get; init; } = string.Empty;
    public string State { get; init; } = string.Empty;
    public string StateCode { get; init; } = string.Empty;
    public string Country { get; init; } = "India";
    public string PostalCode { get; init; } = string.Empty;
    public string PrimaryPhone { get; init; } = string.Empty;
    public string? AlternatePhone { get; init; }
    public string PrimaryEmail { get; init; } = string.Empty;
    public string? CcEmailAddresses { get; init; }
    public string? GstNumber { get; init; }
    public string? PanNumber { get; init; }
    public string TaxRegistrationStatus { get; init; } = "Registered";
    public bool IsIgstApplicable { get; init; }
    public bool TdsApplicable { get; init; }
    public decimal? DefaultTdsRate { get; init; }
    public bool ExistingTenantBeforeSystem { get; init; }
    public DateOnly? OriginalRentalStartDate { get; init; }
    public string? MigrationRemarks { get; init; }
    public uint RowVersion { get; init; }
}

public sealed record TenantResponse
{
    public Guid Id { get; init; }
    public string TenantCode { get; init; } = string.Empty;
    public string TenantType { get; init; } = string.Empty;
    public string LegalName { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string? ContactPersonName { get; init; }
    public string BillingAddressLine1 { get; init; } = string.Empty;
    public string? BillingAddressLine2 { get; init; }
    public string City { get; init; } = string.Empty;
    public string State { get; init; } = string.Empty;
    public string StateCode { get; init; } = string.Empty;
    public string Country { get; init; } = string.Empty;
    public string PostalCode { get; init; } = string.Empty;
    public string PrimaryPhone { get; init; } = string.Empty;
    public string? AlternatePhone { get; init; }
    public string PrimaryEmail { get; init; } = string.Empty;
    public string? CcEmailAddresses { get; init; }
    public string? GstNumber { get; init; }
    public string? PanNumber { get; init; }
    public string TaxRegistrationStatus { get; init; } = string.Empty;
    public bool IsIgstApplicable { get; init; }
    public bool TdsApplicable { get; init; }
    public decimal? DefaultTdsRate { get; init; }
    public bool ExistingTenantBeforeSystem { get; init; }
    public DateOnly? OriginalRentalStartDate { get; init; }
    public string? MigrationRemarks { get; init; }
    public bool IsActive { get; init; }
    public int ActiveAgreementCount { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }
    public string? UpdatedBy { get; init; }
    public uint RowVersion { get; init; }
}

public sealed class TenantQuery : PageQuery
{
    public bool? IsActive { get; set; }
    public string? TenantType { get; set; }
    public bool? ExistingTenantBeforeSystem { get; set; }
}

public sealed record RentalAgreementRequest
{
    public Guid HotelId { get; init; }
    public Guid TenantId { get; init; }
    public string AgreementNumber { get; init; } = string.Empty;
    public string RentalLocationName { get; init; } = string.Empty;
    public string ShopOrUnitNumber { get; init; } = string.Empty;
    public string? Floor { get; init; }
    public string? UsageDescription { get; init; }
    public decimal AreaInSquareFeet { get; init; }
    public DateOnly AgreementStartDate { get; init; }
    public DateOnly? AgreementEndDate { get; init; }
    public DateOnly BillingStartDate { get; init; }
    public int LockInPeriodMonths { get; init; }
    public int NoticePeriodMonths { get; init; }
    public decimal SecurityDepositAmount { get; init; }
    public decimal AdvancePaymentAmount { get; init; }
    public decimal MonthlyRentAmount { get; init; }
    public int? PaymentDueDay { get; init; }
    public bool InterestApplicable { get; init; }
    public decimal? InterestRate { get; init; }
    public bool RentEscalationApplicable { get; init; }
    public decimal? EscalationPercentage { get; init; }
    public int? EscalationFrequencyMonths { get; init; }
    public DateOnly? NextEscalationDate { get; init; }
    public bool IsAutoInvoiceEnabled { get; init; } = true;
    public bool IsUnitExclusive { get; init; } = true;
    public string? Remarks { get; init; }

    /// <summary>Administrators may allow an overlapping exclusive agreement with a recorded reason.</summary>
    public bool OverrideOverlap { get; init; }

    public string? OverlapOverrideReason { get; init; }
    public uint RowVersion { get; init; }
}

public sealed record RentalAgreementResponse
{
    public Guid Id { get; init; }
    public Guid HotelId { get; init; }
    public string HotelName { get; init; } = string.Empty;
    public string HotelStateCode { get; init; } = string.Empty;
    public Guid TenantId { get; init; }
    public string TenantName { get; init; } = string.Empty;
    public string TenantStateCode { get; init; } = string.Empty;
    public bool TenantIsIgstApplicable { get; init; }
    public string AgreementNumber { get; init; } = string.Empty;
    public string RentalLocationName { get; init; } = string.Empty;
    public string ShopOrUnitNumber { get; init; } = string.Empty;
    public string? Floor { get; init; }
    public string? UsageDescription { get; init; }
    public decimal AreaInSquareFeet { get; init; }
    public DateOnly AgreementStartDate { get; init; }
    public DateOnly? AgreementEndDate { get; init; }
    public DateOnly BillingStartDate { get; init; }
    public int LockInPeriodMonths { get; init; }
    public int NoticePeriodMonths { get; init; }
    public decimal SecurityDepositAmount { get; init; }
    public decimal AdvancePaymentAmount { get; init; }
    public decimal MonthlyRentAmount { get; init; }
    public int? PaymentDueDay { get; init; }
    public bool InterestApplicable { get; init; }
    public decimal? InterestRate { get; init; }
    public bool RentEscalationApplicable { get; init; }
    public decimal? EscalationPercentage { get; init; }
    public int? EscalationFrequencyMonths { get; init; }
    public DateOnly? NextEscalationDate { get; init; }
    public bool IsAutoInvoiceEnabled { get; init; }
    public bool IsUnitExclusive { get; init; }
    public DateOnly? TerminationDate { get; init; }
    public string? TerminationReason { get; init; }
    public string? Remarks { get; init; }
    public bool HasDocument { get; init; }
    public string? OverlapOverrideReason { get; init; }
    public Guid? RenewedFromAgreementId { get; init; }
    public bool IsActive { get; init; }

    /// <summary>Set when the tenant's IGST flag disagrees with the hotel and tenant state codes.</summary>
    public string? TaxModeWarning { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }
    public uint RowVersion { get; init; }
}

public sealed class RentalAgreementQuery : PageQuery
{
    public Guid? HotelId { get; set; }
    public Guid? TenantId { get; set; }
    public bool? IsActive { get; set; }

    /// <summary>"Current", "Terminated" or "Expired".</summary>
    public string? Status { get; set; }
}

public sealed record TerminateAgreementRequest(DateOnly TerminationDate, string Reason);

public sealed record RenewAgreementRequest
{
    public string AgreementNumber { get; init; } = string.Empty;
    public DateOnly AgreementStartDate { get; init; }
    public DateOnly? AgreementEndDate { get; init; }
    public decimal MonthlyRentAmount { get; init; }
    public string? Remarks { get; init; }
}

public sealed record OpeningBalanceRequest
{
    public Guid HotelId { get; init; }
    public Guid TenantId { get; init; }
    public Guid? RentalAgreementId { get; init; }
    public DateOnly AsOfDate { get; init; }
    public decimal Amount { get; init; }
    public string? Reference { get; init; }
    public string? Remarks { get; init; }
}

public sealed record OpeningBalanceResponse
{
    public Guid Id { get; init; }
    public Guid HotelId { get; init; }
    public Guid TenantId { get; init; }
    public string TenantName { get; init; } = string.Empty;
    public Guid? RentalAgreementId { get; init; }
    public DateOnly AsOfDate { get; init; }
    public decimal Amount { get; init; }
    public string? Reference { get; init; }
    public string? Remarks { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
