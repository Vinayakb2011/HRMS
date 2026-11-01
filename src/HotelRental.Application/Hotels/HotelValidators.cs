using FluentValidation;
using HotelRental.Contracts.Hotels;
using HotelRental.Domain.Hotels;
using HotelRental.Domain.Validation;

namespace HotelRental.Application.Hotels;

internal static class ValidationRules
{
    public static IRuleBuilderOptions<T, string?> ValidPhone<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(value => string.IsNullOrWhiteSpace(value) || IndianIdentifiers.IsValidPhone(value.Trim()))
            .WithMessage("'{PropertyName}' must be a valid telephone number.");

    public static IRuleBuilderOptions<T, string> ValidStateCode<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(IndianIdentifiers.IsValidStateCode).WithMessage("'{PropertyName}' must be a valid two-digit GST state code.");

    public static IRuleBuilderOptions<T, string?> ValidGstin<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(value => string.IsNullOrWhiteSpace(value) || IndianIdentifiers.IsValidGstin(value.Trim().ToUpperInvariant()))
            .WithMessage("'{PropertyName}' is not a valid GSTIN (format or check digit).");

    public static IRuleBuilderOptions<T, string?> ValidPan<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(value => string.IsNullOrWhiteSpace(value) || IndianIdentifiers.IsValidPan(value.Trim().ToUpperInvariant()))
            .WithMessage("'{PropertyName}' is not a valid PAN.");

    public static IRuleBuilderOptions<T, decimal> ValidTaxRate<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.InclusiveBetween(0m, 100m).PrecisionScale(7, 4, ignoreTrailingZeros: true);

    public static IRuleBuilderOptions<T, string?> ValidTimeZone<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(value => value is not null && TimeZoneInfo.TryFindSystemTimeZoneById(value, out _))
            .WithMessage("'{PropertyName}' must be a valid time-zone identifier, for example Asia/Kolkata.");

    public static bool GstMatches(string? gst, string? pan, string? stateCode)
    {
        if (string.IsNullOrWhiteSpace(gst))
        {
            return true;
        }

        var normalized = gst.Trim().ToUpperInvariant();
        if (!IndianIdentifiers.IsValidGstin(normalized))
        {
            return true;
        }

        var panMatches = string.IsNullOrWhiteSpace(pan) || IndianIdentifiers.GstinPan(normalized) == pan.Trim().ToUpperInvariant();
        var stateMatches = string.IsNullOrWhiteSpace(stateCode) || IndianIdentifiers.GstinStateCode(normalized) == stateCode.Trim();
        return panMatches && stateMatches;
    }
}

public sealed class HotelRequestValidator : AbstractValidator<HotelRequest>
{
    public HotelRequestValidator()
    {
        RuleFor(x => x.HotelCode).NotEmpty().MaximumLength(20).Matches("^[A-Za-z0-9_-]+$");
        RuleFor(x => x.LegalName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.AddressLine1).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AddressLine2).MaximumLength(200);
        RuleFor(x => x.Landmark).MaximumLength(150);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.District).MaximumLength(100);
        RuleFor(x => x.State).NotEmpty().MaximumLength(100);
        RuleFor(x => x.StateCode).ValidStateCode();
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PostalCode).NotEmpty().Must(IndianIdentifiers.IsValidPinCode).WithMessage("'Postal Code' must be a six-digit PIN code.");
        RuleFor(x => x.PhoneNumber).NotEmpty().ValidPhone();
        RuleFor(x => x.AlternatePhoneNumber).ValidPhone();
        RuleFor(x => x.EmailAddress).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Website).MaximumLength(256)
            .Must(value => string.IsNullOrWhiteSpace(value) ||
                           (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"))
            .WithMessage("'Website' must be an absolute http or https address.");
        RuleFor(x => x.GstNumber).NotEmpty().ValidGstin();
        RuleFor(x => x.PanNumber).NotEmpty().ValidPan();
        RuleFor(x => x).Must(x => ValidationRules.GstMatches(x.GstNumber, x.PanNumber, x.StateCode))
            .WithName("GstNumber")
            .WithMessage("The GSTIN must contain the hotel's PAN and start with its state code.");
        RuleFor(x => x.CinNumber).Must(value => string.IsNullOrWhiteSpace(value) || IndianIdentifiers.IsValidCin(value.Trim().ToUpperInvariant()))
            .WithMessage("'Cin Number' is not a valid Corporate Identification Number.");
        RuleFor(x => x.AuthorizedSignatoryName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.DefaultCurrency).Equal("INR").WithMessage("Only INR is supported.");
        RuleFor(x => x.DefaultTimeZone).ValidTimeZone();
        RuleFor(x => x.FinancialYearStartMonth).InclusiveBetween(1, 12);
        RuleFor(x => x.DefaultPaymentDueDay).InclusiveBetween(1, 28);
        RuleFor(x => x.DefaultCgstRate).ValidTaxRate();
        RuleFor(x => x.DefaultSgstRate).ValidTaxRate().Equal(x => x.DefaultCgstRate).WithMessage("CGST and SGST rates must be equal.");
        RuleFor(x => x.DefaultIgstRate).ValidTaxRate();
        RuleFor(x => x.InvoiceTerms).MaximumLength(4000);
        RuleFor(x => x.PaymentInstructions).MaximumLength(4000);
    }
}

public sealed class BankAccountRequestValidator : AbstractValidator<BankAccountRequest>
{
    public BankAccountRequestValidator()
    {
        RuleFor(x => x.AccountDisplayName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.AccountHolderName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.BankName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.BranchName).MaximumLength(150);
        RuleFor(x => x.AccountNumber).NotEmpty().Must(IndianIdentifiers.IsValidBankAccountNumber)
            .WithMessage("'Account Number' must contain 6 to 18 digits.");
        RuleFor(x => x.IfscCode).NotEmpty().Must(value => IndianIdentifiers.IsValidIfsc(value.Trim().ToUpperInvariant()))
            .WithMessage("'IFSC Code' is not valid.");
        RuleFor(x => x.AccountType).IsEnumName(typeof(BankAccountType), caseSensitive: false);
        RuleFor(x => x.UpiId).MaximumLength(256)
            .Must(value => string.IsNullOrWhiteSpace(value) || IndianIdentifiers.IsValidUpiId(value.Trim()))
            .WithMessage("'UPI Id' is not valid, for example hotel@okbank.");
        RuleFor(x => x.UpiId).NotEmpty().When(x => x.IncludeUpiQrCodeOnInvoice)
            .WithMessage("A UPI ID is required to print a UPI QR code.");
        RuleFor(x => x.PaymentPayeeName).MaximumLength(100);
        RuleFor(x => x.EffectiveFrom).NotEmpty();
        RuleFor(x => x.EffectiveTo).GreaterThanOrEqualTo(x => x.EffectiveFrom).When(x => x.EffectiveTo is not null);
    }
}
