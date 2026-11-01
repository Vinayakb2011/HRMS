using FluentValidation;
using HotelRental.Application.Hotels;
using HotelRental.Contracts.Tenants;
using HotelRental.Domain.Tenants;
using HotelRental.Domain.Validation;

namespace HotelRental.Application.Tenants;

public sealed class TenantRequestValidator : AbstractValidator<TenantRequest>
{
    public TenantRequestValidator()
    {
        RuleFor(x => x.TenantCode).NotEmpty().MaximumLength(20).Matches("^[A-Za-z0-9_-]+$");
        RuleFor(x => x.TenantType).IsEnumName(typeof(TenantType), caseSensitive: false);
        RuleFor(x => x.LegalName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.ContactPersonName).MaximumLength(150);
        RuleFor(x => x.BillingAddressLine1).NotEmpty().MaximumLength(200);
        RuleFor(x => x.BillingAddressLine2).MaximumLength(200);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.State).NotEmpty().MaximumLength(100);
        RuleFor(x => x.StateCode).ValidStateCode();
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PostalCode).NotEmpty().Must(IndianIdentifiers.IsValidPinCode)
            .When(x => x.Country.Equals("India", StringComparison.OrdinalIgnoreCase))
            .WithMessage("'Postal Code' must be a six-digit PIN code.");
        RuleFor(x => x.PrimaryPhone).NotEmpty().ValidPhone();
        RuleFor(x => x.AlternatePhone).ValidPhone();
        RuleFor(x => x.PrimaryEmail).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.CcEmailAddresses).MaximumLength(1000)
            .Must(BeValidEmailList).WithMessage("'CC Email Addresses' must be valid addresses separated by ';' or ','.");
        RuleFor(x => x.TaxRegistrationStatus).IsEnumName(typeof(TaxRegistrationStatus), caseSensitive: false);
        RuleFor(x => x.GstNumber).ValidGstin();
        RuleFor(x => x.GstNumber).NotEmpty()
            .When(x => x.TaxRegistrationStatus.Equals(nameof(Domain.Tenants.TaxRegistrationStatus.Registered), StringComparison.OrdinalIgnoreCase))
            .WithMessage("A GSTIN is required for registered tenants.");
        RuleFor(x => x.PanNumber).ValidPan();
        RuleFor(x => x).Must(x => ValidationRules.GstMatches(x.GstNumber, x.PanNumber, x.StateCode))
            .WithName("GstNumber")
            .WithMessage("The GSTIN must contain the tenant's PAN and start with the tenant's state code.");
        RuleFor(x => x.DefaultTdsRate).InclusiveBetween(0m, 100m).When(x => x.DefaultTdsRate is not null);
        RuleFor(x => x.DefaultTdsRate).NotNull().When(x => x.TdsApplicable)
            .WithMessage("A default TDS rate is required when TDS is applicable.");
        RuleFor(x => x.OriginalRentalStartDate).NotNull().When(x => x.ExistingTenantBeforeSystem)
            .WithMessage("Record the original rental start date for tenants migrated from the manual process.");
        RuleFor(x => x.MigrationRemarks).MaximumLength(2000);
    }

    private static bool BeValidEmailList(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        return value.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .All(email => email.Length <= 256 && email.Contains('@') && !email.Contains(' ') &&
                          System.Net.Mail.MailAddress.TryCreate(email, out _));
    }
}

public sealed class RentalAgreementRequestValidator : AbstractValidator<RentalAgreementRequest>
{
    public RentalAgreementRequestValidator()
    {
        RuleFor(x => x.HotelId).NotEmpty();
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.AgreementNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.RentalLocationName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.ShopOrUnitNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Floor).MaximumLength(30);
        RuleFor(x => x.UsageDescription).MaximumLength(500);
        RuleFor(x => x.AreaInSquareFeet).GreaterThanOrEqualTo(0).PrecisionScale(12, 2, true);
        RuleFor(x => x.AgreementStartDate).NotEmpty();
        RuleFor(x => x.AgreementEndDate).GreaterThanOrEqualTo(x => x.AgreementStartDate).When(x => x.AgreementEndDate is not null);
        RuleFor(x => x.BillingStartDate).NotEmpty().GreaterThanOrEqualTo(x => x.AgreementStartDate)
            .WithMessage("'Billing Start Date' cannot be before the agreement start date.");
        RuleFor(x => x.BillingStartDate).LessThanOrEqualTo(x => x.AgreementEndDate!.Value).When(x => x.AgreementEndDate is not null)
            .WithMessage("'Billing Start Date' cannot be after the agreement end date.");
        RuleFor(x => x.LockInPeriodMonths).InclusiveBetween(0, 600);
        RuleFor(x => x.NoticePeriodMonths).InclusiveBetween(0, 120);
        RuleFor(x => x.SecurityDepositAmount).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.AdvancePaymentAmount).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.MonthlyRentAmount).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.PaymentDueDay).InclusiveBetween(1, 28).When(x => x.PaymentDueDay is not null);
        RuleFor(x => x.InterestRate).NotNull().InclusiveBetween(0m, 100m).When(x => x.InterestApplicable);
        RuleFor(x => x.EscalationPercentage).NotNull().InclusiveBetween(0m, 100m).When(x => x.RentEscalationApplicable);
        RuleFor(x => x.EscalationFrequencyMonths).NotNull().InclusiveBetween(1, 120).When(x => x.RentEscalationApplicable);
        RuleFor(x => x.NextEscalationDate).NotNull().When(x => x.RentEscalationApplicable);
        RuleFor(x => x.Remarks).MaximumLength(2000);
        RuleFor(x => x.OverlapOverrideReason).NotEmpty().MaximumLength(1000).When(x => x.OverrideOverlap)
            .WithMessage("A reason is required to override an overlapping agreement.");
    }
}

public sealed class TerminateAgreementRequestValidator : AbstractValidator<TerminateAgreementRequest>
{
    public TerminateAgreementRequestValidator()
    {
        RuleFor(x => x.TerminationDate).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}

public sealed class RenewAgreementRequestValidator : AbstractValidator<RenewAgreementRequest>
{
    public RenewAgreementRequestValidator()
    {
        RuleFor(x => x.AgreementNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.AgreementStartDate).NotEmpty();
        RuleFor(x => x.AgreementEndDate).GreaterThanOrEqualTo(x => x.AgreementStartDate).When(x => x.AgreementEndDate is not null);
        RuleFor(x => x.MonthlyRentAmount).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Remarks).MaximumLength(2000);
    }
}

public sealed class OpeningBalanceRequestValidator : AbstractValidator<OpeningBalanceRequest>
{
    public OpeningBalanceRequestValidator()
    {
        RuleFor(x => x.HotelId).NotEmpty();
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.AsOfDate).NotEmpty();
        RuleFor(x => x.Amount).NotEqual(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Reference).MaximumLength(100);
        RuleFor(x => x.Remarks).MaximumLength(1000);
    }
}
