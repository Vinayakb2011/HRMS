using FluentValidation;
using HotelRental.Application.Hotels;
using HotelRental.Contracts.Charges;
using HotelRental.Domain.Billing;

namespace HotelRental.Application.Charges;

public sealed class ChargeTypeRequestValidator : AbstractValidator<ChargeTypeRequest>
{
    public ChargeTypeRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20).Matches("^[A-Za-z0-9_-]+$");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.CalculationMethod).IsEnumName(typeof(CalculationMethod), caseSensitive: false)
            .NotEqual(nameof(CalculationMethod.FormulaBased)).WithMessage("Formula-based charges are reserved for a future release.");
        RuleFor(x => x.InvoiceMode).IsEnumName(typeof(InvoiceMode), caseSensitive: false);
        RuleFor(x => x.InvoiceCategory).IsEnumName(typeof(InvoiceCategory), caseSensitive: false)
            .Must(value => value is not (nameof(InvoiceCategory.Consolidated) or nameof(InvoiceCategory.CreditNote) or nameof(InvoiceCategory.DebitNote)))
            .WithMessage("Choose a charge invoice category, not Consolidated, Credit Note or Debit Note.");
        RuleFor(x => x.DefaultCgstRate).ValidTaxRate();
        RuleFor(x => x.DefaultSgstRate).ValidTaxRate().Equal(x => x.DefaultCgstRate).WithMessage("CGST and SGST rates must be equal.");
        RuleFor(x => x.DefaultIgstRate).ValidTaxRate();
        RuleFor(x => x.SacCode).MaximumLength(10).Matches("^[0-9]{4,8}$").When(x => !string.IsNullOrWhiteSpace(x.SacCode));
        RuleFor(x => x.DisplayOrder).InclusiveBetween(0, 1000);
    }
}

public sealed class ChargeConfigurationRequestValidator : AbstractValidator<ChargeConfigurationRequest>
{
    public ChargeConfigurationRequestValidator()
    {
        RuleFor(x => x.RentalAgreementId).NotEmpty();
        RuleFor(x => x.ChargeTypeId).NotEmpty();
        RuleFor(x => x.BillingFrequency).IsEnumName(typeof(BillingFrequency), caseSensitive: false);
        RuleFor(x => x.FixedAmount).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true).When(x => x.FixedAmount is not null);
        RuleFor(x => x.RatePerSquareFoot).GreaterThanOrEqualTo(0).PrecisionScale(12, 4, true).When(x => x.RatePerSquareFoot is not null);
        RuleFor(x => x.AreaInSquareFeet).GreaterThan(0).PrecisionScale(12, 2, true).When(x => x.AreaInSquareFeet is not null);
        RuleFor(x => x.MinimumCharge).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true).When(x => x.MinimumCharge is not null);
        RuleFor(x => x.CgstRate).ValidTaxRate();
        RuleFor(x => x.SgstRate).ValidTaxRate().Equal(x => x.CgstRate).WithMessage("CGST and SGST rates must be equal.");
        RuleFor(x => x.IgstRate).ValidTaxRate();
        RuleFor(x => x.InvoiceMode).IsEnumName(typeof(InvoiceMode), caseSensitive: false);
        RuleFor(x => x.EffectiveFrom).NotEmpty();
        RuleFor(x => x.EffectiveTo).GreaterThanOrEqualTo(x => x.EffectiveFrom).When(x => x.EffectiveTo is not null);
        RuleFor(x => x.LineDescription).MaximumLength(200);
    }
}
