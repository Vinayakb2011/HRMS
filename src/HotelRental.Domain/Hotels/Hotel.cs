using HotelRental.Domain.Common;

namespace HotelRental.Domain.Hotels;

public sealed class Hotel : MasterEntity
{
    public required string HotelCode { get; set; }
    public required string LegalName { get; set; }
    public required string DisplayName { get; set; }
    public required string AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? Landmark { get; set; }
    public required string City { get; set; }
    public string? District { get; set; }
    public required string State { get; set; }
    public required string StateCode { get; set; }
    public string Country { get; set; } = "India";
    public required string PostalCode { get; set; }
    public required string PhoneNumber { get; set; }
    public string? AlternatePhoneNumber { get; set; }
    public required string EmailAddress { get; set; }
    public string? Website { get; set; }
    public required string GstNumber { get; set; }
    public required string PanNumber { get; set; }
    public string? CinNumber { get; set; }

    /// <summary>Storage key of the logo image, never a user-supplied path.</summary>
    public string? LogoPath { get; set; }

    public required string AuthorizedSignatoryName { get; set; }
    public string? SignatureImagePath { get; set; }
    public string DefaultCurrency { get; set; } = "INR";
    public string DefaultTimeZone { get; set; } = "Asia/Kolkata";
    public int FinancialYearStartMonth { get; set; } = 4;
    public int DefaultPaymentDueDay { get; set; } = 10;
    public decimal DefaultCgstRate { get; set; } = 9m;
    public decimal DefaultSgstRate { get; set; } = 9m;
    public decimal DefaultIgstRate { get; set; } = 18m;
    public bool IsUpiEnabled { get; set; } = true;
    public string? InvoiceTerms { get; set; }
    public string? PaymentInstructions { get; set; }

    public ICollection<HotelBankAccount> BankAccounts { get; } = [];
}

public enum BankAccountType
{
    Savings,
    Current,
    CashCredit,
    Overdraft,
}

public sealed class HotelBankAccount : MasterEntity
{
    public Guid HotelId { get; set; }
    public Hotel? Hotel { get; set; }
    public required string AccountDisplayName { get; set; }
    public required string AccountHolderName { get; set; }
    public required string BankName { get; set; }
    public string? BranchName { get; set; }

    [SensitiveData(VisibleTrailingCharacters = 4)]
    public required string AccountNumber { get; set; }

    public required string IfscCode { get; set; }
    public BankAccountType AccountType { get; set; } = BankAccountType.Current;
    public string? UpiId { get; set; }
    public string? PaymentPayeeName { get; set; }
    public bool IsDefaultForInvoice { get; set; }
    public bool IncludeBankDetailsOnInvoice { get; set; } = true;
    public bool IncludeUpiQrCodeOnInvoice { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }

    public bool IsEffectiveOn(DateOnly date) => EffectiveFrom <= date && (EffectiveTo is null || EffectiveTo >= date);
}
