using HotelRental.Contracts.Common;

namespace HotelRental.Contracts.Hotels;

public sealed record HotelRequest
{
    public string HotelCode { get; init; } = string.Empty;
    public string LegalName { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string AddressLine1 { get; init; } = string.Empty;
    public string? AddressLine2 { get; init; }
    public string? Landmark { get; init; }
    public string City { get; init; } = string.Empty;
    public string? District { get; init; }
    public string State { get; init; } = string.Empty;
    public string StateCode { get; init; } = string.Empty;
    public string Country { get; init; } = "India";
    public string PostalCode { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string? AlternatePhoneNumber { get; init; }
    public string EmailAddress { get; init; } = string.Empty;
    public string? Website { get; init; }
    public string GstNumber { get; init; } = string.Empty;
    public string PanNumber { get; init; } = string.Empty;
    public string? CinNumber { get; init; }
    public string AuthorizedSignatoryName { get; init; } = string.Empty;
    public string DefaultCurrency { get; init; } = "INR";
    public string DefaultTimeZone { get; init; } = "Asia/Kolkata";
    public int FinancialYearStartMonth { get; init; } = 4;
    public int DefaultPaymentDueDay { get; init; } = 10;
    public decimal DefaultCgstRate { get; init; } = 9m;
    public decimal DefaultSgstRate { get; init; } = 9m;
    public decimal DefaultIgstRate { get; init; } = 18m;
    public bool IsUpiEnabled { get; init; } = true;
    public string? InvoiceTerms { get; init; }
    public string? PaymentInstructions { get; init; }

    /// <summary>Concurrency token from the last read; ignored on create.</summary>
    public uint RowVersion { get; init; }
}

public sealed record HotelResponse
{
    public Guid Id { get; init; }
    public string HotelCode { get; init; } = string.Empty;
    public string LegalName { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string AddressLine1 { get; init; } = string.Empty;
    public string? AddressLine2 { get; init; }
    public string? Landmark { get; init; }
    public string City { get; init; } = string.Empty;
    public string? District { get; init; }
    public string State { get; init; } = string.Empty;
    public string StateCode { get; init; } = string.Empty;
    public string Country { get; init; } = string.Empty;
    public string PostalCode { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string? AlternatePhoneNumber { get; init; }
    public string EmailAddress { get; init; } = string.Empty;
    public string? Website { get; init; }
    public string GstNumber { get; init; } = string.Empty;
    public string PanNumber { get; init; } = string.Empty;
    public string? CinNumber { get; init; }
    public bool HasLogo { get; init; }
    public string AuthorizedSignatoryName { get; init; } = string.Empty;
    public bool HasSignature { get; init; }
    public string DefaultCurrency { get; init; } = string.Empty;
    public string DefaultTimeZone { get; init; } = string.Empty;
    public int FinancialYearStartMonth { get; init; }
    public int DefaultPaymentDueDay { get; init; }
    public decimal DefaultCgstRate { get; init; }
    public decimal DefaultSgstRate { get; init; }
    public decimal DefaultIgstRate { get; init; }
    public bool IsUpiEnabled { get; init; }
    public string? InvoiceTerms { get; init; }
    public string? PaymentInstructions { get; init; }
    public bool IsActive { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }
    public string? UpdatedBy { get; init; }
    public uint RowVersion { get; init; }
}

public sealed class HotelQuery : PageQuery
{
    public bool? IsActive { get; set; }
}

public sealed record BankAccountRequest
{
    public string AccountDisplayName { get; init; } = string.Empty;
    public string AccountHolderName { get; init; } = string.Empty;
    public string BankName { get; init; } = string.Empty;
    public string? BranchName { get; init; }
    public string AccountNumber { get; init; } = string.Empty;
    public string IfscCode { get; init; } = string.Empty;
    public string AccountType { get; init; } = "Current";
    public string? UpiId { get; init; }
    public string? PaymentPayeeName { get; init; }
    public bool IsDefaultForInvoice { get; init; }
    public bool IncludeBankDetailsOnInvoice { get; init; } = true;
    public bool IncludeUpiQrCodeOnInvoice { get; init; }
    public DateOnly EffectiveFrom { get; init; }
    public DateOnly? EffectiveTo { get; init; }
    public uint RowVersion { get; init; }
}

public sealed record BankAccountResponse
{
    public Guid Id { get; init; }
    public Guid HotelId { get; init; }
    public string AccountDisplayName { get; init; } = string.Empty;
    public string AccountHolderName { get; init; } = string.Empty;
    public string BankName { get; init; } = string.Empty;
    public string? BranchName { get; init; }
    public string AccountNumber { get; init; } = string.Empty;
    public string IfscCode { get; init; } = string.Empty;
    public string AccountType { get; init; } = string.Empty;
    public string? UpiId { get; init; }
    public string? PaymentPayeeName { get; init; }
    public bool IsDefaultForInvoice { get; init; }
    public bool IncludeBankDetailsOnInvoice { get; init; }
    public bool IncludeUpiQrCodeOnInvoice { get; init; }
    public DateOnly EffectiveFrom { get; init; }
    public DateOnly? EffectiveTo { get; init; }
    public bool IsActive { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }
    public uint RowVersion { get; init; }
}
