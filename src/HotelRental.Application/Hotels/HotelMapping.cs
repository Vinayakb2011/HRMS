using System.Linq.Expressions;
using HotelRental.Contracts.Hotels;
using HotelRental.Domain.Hotels;

namespace HotelRental.Application.Hotels;

internal static class HotelMapping
{
    public static readonly Expression<Func<Hotel, HotelResponse>> ToResponse = h => new HotelResponse
    {
        Id = h.Id,
        HotelCode = h.HotelCode,
        LegalName = h.LegalName,
        DisplayName = h.DisplayName,
        AddressLine1 = h.AddressLine1,
        AddressLine2 = h.AddressLine2,
        Landmark = h.Landmark,
        City = h.City,
        District = h.District,
        State = h.State,
        StateCode = h.StateCode,
        Country = h.Country,
        PostalCode = h.PostalCode,
        PhoneNumber = h.PhoneNumber,
        AlternatePhoneNumber = h.AlternatePhoneNumber,
        EmailAddress = h.EmailAddress,
        Website = h.Website,
        GstNumber = h.GstNumber,
        PanNumber = h.PanNumber,
        CinNumber = h.CinNumber,
        HasLogo = h.LogoPath != null,
        AuthorizedSignatoryName = h.AuthorizedSignatoryName,
        HasSignature = h.SignatureImagePath != null,
        DefaultCurrency = h.DefaultCurrency,
        DefaultTimeZone = h.DefaultTimeZone,
        FinancialYearStartMonth = h.FinancialYearStartMonth,
        DefaultPaymentDueDay = h.DefaultPaymentDueDay,
        DefaultCgstRate = h.DefaultCgstRate,
        DefaultSgstRate = h.DefaultSgstRate,
        DefaultIgstRate = h.DefaultIgstRate,
        IsUpiEnabled = h.IsUpiEnabled,
        InvoiceTerms = h.InvoiceTerms,
        PaymentInstructions = h.PaymentInstructions,
        IsActive = h.IsActive,
        CreatedAt = h.CreatedAt,
        CreatedBy = h.CreatedBy,
        UpdatedAt = h.UpdatedAt,
        UpdatedBy = h.UpdatedBy,
        RowVersion = h.RowVersion,
    };

    public static void Apply(Hotel hotel, HotelRequest request)
    {
        hotel.LegalName = request.LegalName.Trim();
        hotel.DisplayName = request.DisplayName.Trim();
        hotel.AddressLine1 = request.AddressLine1.Trim();
        hotel.AddressLine2 = Clean(request.AddressLine2);
        hotel.Landmark = Clean(request.Landmark);
        hotel.City = request.City.Trim();
        hotel.District = Clean(request.District);
        hotel.State = request.State.Trim();
        hotel.StateCode = request.StateCode.Trim();
        hotel.Country = request.Country.Trim();
        hotel.PostalCode = request.PostalCode.Trim();
        hotel.PhoneNumber = request.PhoneNumber.Trim();
        hotel.AlternatePhoneNumber = Clean(request.AlternatePhoneNumber);
        hotel.EmailAddress = request.EmailAddress.Trim();
        hotel.Website = Clean(request.Website);
        hotel.GstNumber = request.GstNumber.Trim().ToUpperInvariant();
        hotel.PanNumber = request.PanNumber.Trim().ToUpperInvariant();
        hotel.CinNumber = Clean(request.CinNumber)?.ToUpperInvariant();
        hotel.AuthorizedSignatoryName = request.AuthorizedSignatoryName.Trim();
        hotel.DefaultCurrency = request.DefaultCurrency;
        hotel.DefaultTimeZone = request.DefaultTimeZone;
        hotel.FinancialYearStartMonth = request.FinancialYearStartMonth;
        hotel.DefaultPaymentDueDay = request.DefaultPaymentDueDay;
        hotel.DefaultCgstRate = request.DefaultCgstRate;
        hotel.DefaultSgstRate = request.DefaultSgstRate;
        hotel.DefaultIgstRate = request.DefaultIgstRate;
        hotel.IsUpiEnabled = request.IsUpiEnabled;
        hotel.InvoiceTerms = Clean(request.InvoiceTerms);
        hotel.PaymentInstructions = Clean(request.PaymentInstructions);
    }

    public static readonly Expression<Func<HotelBankAccount, BankAccountResponse>> ToBankAccountResponse = b => new BankAccountResponse
    {
        Id = b.Id,
        HotelId = b.HotelId,
        AccountDisplayName = b.AccountDisplayName,
        AccountHolderName = b.AccountHolderName,
        BankName = b.BankName,
        BranchName = b.BranchName,
        AccountNumber = b.AccountNumber,
        IfscCode = b.IfscCode,
        AccountType = b.AccountType.ToString(),
        UpiId = b.UpiId,
        PaymentPayeeName = b.PaymentPayeeName,
        IsDefaultForInvoice = b.IsDefaultForInvoice,
        IncludeBankDetailsOnInvoice = b.IncludeBankDetailsOnInvoice,
        IncludeUpiQrCodeOnInvoice = b.IncludeUpiQrCodeOnInvoice,
        EffectiveFrom = b.EffectiveFrom,
        EffectiveTo = b.EffectiveTo,
        IsActive = b.IsActive,
        CreatedAt = b.CreatedAt,
        UpdatedAt = b.UpdatedAt,
        RowVersion = b.RowVersion,
    };

    public static void Apply(HotelBankAccount account, BankAccountRequest request)
    {
        account.AccountDisplayName = request.AccountDisplayName.Trim();
        account.AccountHolderName = request.AccountHolderName.Trim();
        account.BankName = request.BankName.Trim();
        account.BranchName = Clean(request.BranchName);
        account.AccountNumber = request.AccountNumber.Trim();
        account.IfscCode = request.IfscCode.Trim().ToUpperInvariant();
        account.AccountType = Enum.Parse<BankAccountType>(request.AccountType, ignoreCase: true);
        account.UpiId = Clean(request.UpiId);
        account.PaymentPayeeName = Clean(request.PaymentPayeeName);
        account.IncludeBankDetailsOnInvoice = request.IncludeBankDetailsOnInvoice;
        account.IncludeUpiQrCodeOnInvoice = request.IncludeUpiQrCodeOnInvoice;
        account.EffectiveFrom = request.EffectiveFrom;
        account.EffectiveTo = request.EffectiveTo;
    }

    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
