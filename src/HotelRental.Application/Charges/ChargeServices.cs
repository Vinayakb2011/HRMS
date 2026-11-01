using HotelRental.Application.Abstractions;
using HotelRental.Application.Hotels;
using HotelRental.Application.Tenants;
using HotelRental.Contracts.Charges;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Common;
using HotelRental.Domain.Tenants;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Charges;

public interface IChargeTypeService
{
    Task<IReadOnlyList<ChargeTypeResponse>> ListAsync(bool? isActive, CancellationToken cancellationToken);
    Task<ChargeTypeResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<ChargeTypeResponse> CreateAsync(ChargeTypeRequest request, CancellationToken cancellationToken);
    Task<ChargeTypeResponse> UpdateAsync(Guid id, ChargeTypeRequest request, CancellationToken cancellationToken);
    Task<ChargeTypeResponse> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed class ChargeTypeService(IApplicationDbContext db) : IChargeTypeService
{
    public async Task<IReadOnlyList<ChargeTypeResponse>> ListAsync(bool? isActive, CancellationToken cancellationToken)
    {
        var types = db.ChargeTypes.AsNoTracking();
        if (isActive is { } active)
        {
            types = types.Where(t => t.IsActive == active);
        }

        return await types.OrderBy(t => t.DisplayOrder).ThenBy(t => t.Name).Select(Projection).ToListAsync(cancellationToken);
    }

    public async Task<ChargeTypeResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.ChargeTypes.AsNoTracking().Where(t => t.Id == id).Select(Projection).FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException(nameof(ChargeType), id);

    public async Task<ChargeTypeResponse> CreateAsync(ChargeTypeRequest request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.ChargeTypes.AnyAsync(t => t.Code == code, cancellationToken))
        {
            throw new ConflictException($"Charge type code '{code}' is already in use.");
        }

        var type = new ChargeType { Code = code, Name = string.Empty };
        Apply(type, request);
        type.CalculationMethod = Enum.Parse<CalculationMethod>(request.CalculationMethod, true);
        db.ChargeTypes.Add(type);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(type.Id, cancellationToken);
    }

    public async Task<ChargeTypeResponse> UpdateAsync(Guid id, ChargeTypeRequest request, CancellationToken cancellationToken)
    {
        var type = await FindAsync(id, cancellationToken);
        db.Entry(type).Property(t => t.RowVersion).OriginalValue = request.RowVersion;
        var code = request.Code.Trim().ToUpperInvariant();
        var method = Enum.Parse<CalculationMethod>(request.CalculationMethod, true);
        if (type.IsSystem && (code != type.Code || method != type.CalculationMethod))
        {
            throw new BusinessRuleException("The code and calculation method of a built-in charge type cannot be changed.");
        }

        if (method != type.CalculationMethod &&
            await db.TenantChargeConfigurations.AnyAsync(c => c.ChargeTypeId == id, cancellationToken))
        {
            throw new BusinessRuleException("The calculation method cannot change while agreements use this charge type.");
        }

        type.Code = code;
        type.CalculationMethod = method;
        Apply(type, request);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<ChargeTypeResponse> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var type = await FindAsync(id, cancellationToken);
        type.IsActive = isActive;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var type = await FindAsync(id, cancellationToken);
        if (type.IsSystem)
        {
            throw new BusinessRuleException("Built-in charge types cannot be deleted; disable them instead.");
        }

        if (await db.TenantChargeConfigurations.AnyAsync(c => c.ChargeTypeId == id, cancellationToken))
        {
            throw new BusinessRuleException("The charge type is used by agreements; disable it instead.");
        }

        db.ChargeTypes.Remove(type);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static void Apply(ChargeType type, ChargeTypeRequest request)
    {
        type.Name = request.Name.Trim();
        type.Description = HotelMapping.Clean(request.Description);
        type.InvoiceMode = Enum.Parse<InvoiceMode>(request.InvoiceMode, true);
        type.InvoiceCategory = Enum.Parse<InvoiceCategory>(request.InvoiceCategory, true);
        type.TaxApplicable = request.TaxApplicable;
        type.DefaultCgstRate = request.DefaultCgstRate;
        type.DefaultSgstRate = request.DefaultSgstRate;
        type.DefaultIgstRate = request.DefaultIgstRate;
        type.SacCode = HotelMapping.Clean(request.SacCode);
        type.RequiresMonthlyManualEntry = request.RequiresMonthlyManualEntry ||
                                          type.CalculationMethod is CalculationMethod.MeterBased or CalculationMethod.ManualMonthlyAmount;
        type.DisplayOrder = request.DisplayOrder;
    }

    private async Task<ChargeType> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.ChargeTypes.FirstOrDefaultAsync(t => t.Id == id, cancellationToken) ?? throw new NotFoundException(nameof(ChargeType), id);

    private static readonly System.Linq.Expressions.Expression<Func<ChargeType, ChargeTypeResponse>> Projection = t => new ChargeTypeResponse
    {
        Id = t.Id,
        Code = t.Code,
        Name = t.Name,
        Description = t.Description,
        CalculationMethod = t.CalculationMethod.ToString(),
        InvoiceMode = t.InvoiceMode.ToString(),
        InvoiceCategory = t.InvoiceCategory.ToString(),
        TaxApplicable = t.TaxApplicable,
        DefaultCgstRate = t.DefaultCgstRate,
        DefaultSgstRate = t.DefaultSgstRate,
        DefaultIgstRate = t.DefaultIgstRate,
        SacCode = t.SacCode,
        RequiresMonthlyManualEntry = t.RequiresMonthlyManualEntry,
        DisplayOrder = t.DisplayOrder,
        IsSystem = t.IsSystem,
        IsActive = t.IsActive,
        RowVersion = t.RowVersion,
    };
}

public interface IChargeConfigurationService
{
    Task<IReadOnlyList<ChargeConfigurationResponse>> ListAsync(Guid? rentalAgreementId, CancellationToken cancellationToken);
    Task<ChargeConfigurationResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<ChargeConfigurationResponse> CreateAsync(ChargeConfigurationRequest request, CancellationToken cancellationToken);
    Task<ChargeConfigurationResponse> UpdateAsync(Guid id, ChargeConfigurationRequest request, CancellationToken cancellationToken);
    Task<ChargeConfigurationResponse> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
    Task<ChargePreviewResponse> PreviewAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed class ChargeConfigurationService(IApplicationDbContext db) : IChargeConfigurationService, IAgreementRenewalHandler
{
    public async Task<IReadOnlyList<ChargeConfigurationResponse>> ListAsync(Guid? rentalAgreementId, CancellationToken cancellationToken)
    {
        var configurations = db.TenantChargeConfigurations.AsNoTracking();
        if (rentalAgreementId is { } agreementId)
        {
            configurations = configurations.Where(c => c.RentalAgreementId == agreementId);
        }

        return await configurations.OrderBy(c => c.ChargeType!.DisplayOrder).ThenByDescending(c => c.EffectiveFrom)
            .Select(Projection).ToListAsync(cancellationToken);
    }

    public async Task<ChargeConfigurationResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.TenantChargeConfigurations.AsNoTracking().Where(c => c.Id == id).Select(Projection).FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException(nameof(TenantChargeConfiguration), id);

    public async Task<ChargeConfigurationResponse> CreateAsync(ChargeConfigurationRequest request, CancellationToken cancellationToken)
    {
        var configuration = new TenantChargeConfiguration
        {
            RentalAgreementId = request.RentalAgreementId,
            ChargeTypeId = request.ChargeTypeId,
        };
        Apply(configuration, request);
        await ValidateAsync(configuration, cancellationToken);
        db.TenantChargeConfigurations.Add(configuration);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(configuration.Id, cancellationToken);
    }

    public async Task<ChargeConfigurationResponse> UpdateAsync(Guid id, ChargeConfigurationRequest request, CancellationToken cancellationToken)
    {
        var configuration = await FindAsync(id, cancellationToken);
        db.Entry(configuration).Property(c => c.RowVersion).OriginalValue = request.RowVersion;
        if (request.RentalAgreementId != configuration.RentalAgreementId || request.ChargeTypeId != configuration.ChargeTypeId)
        {
            throw new BusinessRuleException("The agreement and charge type of a configuration cannot be changed; end it and add a new one.");
        }

        Apply(configuration, request);
        await ValidateAsync(configuration, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<ChargeConfigurationResponse> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var configuration = await FindAsync(id, cancellationToken);
        configuration.IsActive = isActive;
        if (isActive)
        {
            await ValidateAsync(configuration, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        db.TenantChargeConfigurations.Remove(await FindAsync(id, cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ChargePreviewResponse> PreviewAsync(Guid id, CancellationToken cancellationToken)
    {
        var configuration = await db.TenantChargeConfigurations.AsNoTracking()
                                .Include(c => c.ChargeType)
                                .Include(c => c.RentalAgreement).ThenInclude(a => a!.Tenant)
                                .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
                            ?? throw new NotFoundException(nameof(TenantChargeConfiguration), id);
        var igst = configuration.RentalAgreement!.Tenant!.IsIgstApplicable;
        var mode = TaxCalculator.ModeFor(configuration.TaxApplicable, igst).ToString();
        if (configuration.ChargeType!.CalculationMethod is CalculationMethod.MeterBased or CalculationMethod.ManualMonthlyAmount)
        {
            return new ChargePreviewResponse
            {
                TaxMode = mode,
                Unit = "Month",
                CgstRate = igst ? 0 : configuration.CgstRate,
                SgstRate = igst ? 0 : configuration.SgstRate,
                IgstRate = igst ? configuration.IgstRate : 0,
                Note = "The amount comes from the approved monthly entry for the billing month.",
            };
        }

        var quantity = ChargeCalculator.Calculate(configuration, configuration.ChargeType.CalculationMethod,
            configuration.RentalAgreement.AreaInSquareFeet);
        var amounts = TaxCalculator.Calculate(quantity.TaxableAmount, configuration.TaxApplicable, igst, configuration.Rates);
        return new ChargePreviewResponse
        {
            TaxMode = mode,
            Quantity = quantity.Quantity,
            Unit = quantity.Unit,
            Rate = quantity.Rate,
            TaxableAmount = amounts.TaxableAmount,
            CgstRate = amounts.CgstRate,
            CgstAmount = amounts.CgstAmount,
            SgstRate = amounts.SgstRate,
            SgstAmount = amounts.SgstAmount,
            IgstRate = amounts.IgstRate,
            IgstAmount = amounts.IgstAmount,
            TotalAmount = amounts.TotalAmount,
            Note = configuration.MinimumCharge is { } minimum && quantity.TaxableAmount == minimum ? "Minimum charge applied." : null,
        };
    }

    public async Task OnRenewedAsync(RentalAgreement previous, RentalAgreement renewal, CancellationToken cancellationToken)
    {
        var current = await db.TenantChargeConfigurations
            .Include(c => c.ChargeType)
            .Where(c => c.RentalAgreementId == previous.Id && c.IsActive)
            .ToListAsync(cancellationToken);
        foreach (var configuration in current.Where(c => c.EffectiveTo is null || c.EffectiveTo >= renewal.AgreementStartDate))
        {
            db.TenantChargeConfigurations.Add(new TenantChargeConfiguration
            {
                RentalAgreementId = renewal.Id,
                ChargeTypeId = configuration.ChargeTypeId,
                BillingFrequency = configuration.BillingFrequency,
                FixedAmount = configuration.ChargeType!.InvoiceCategory == InvoiceCategory.MonthlyRental
                    ? renewal.MonthlyRentAmount
                    : configuration.FixedAmount,
                RatePerSquareFoot = configuration.RatePerSquareFoot,
                AreaInSquareFeet = configuration.AreaInSquareFeet,
                MinimumCharge = configuration.MinimumCharge,
                TaxApplicable = configuration.TaxApplicable,
                CgstRate = configuration.CgstRate,
                SgstRate = configuration.SgstRate,
                IgstRate = configuration.IgstRate,
                InvoiceMode = configuration.InvoiceMode,
                EffectiveFrom = renewal.AgreementStartDate,
                EffectiveTo = renewal.AgreementEndDate,
                IsAutoBillEnabled = configuration.IsAutoBillEnabled,
                LineDescription = configuration.LineDescription,
            });
        }
    }

    private async Task ValidateAsync(TenantChargeConfiguration configuration, CancellationToken cancellationToken)
    {
        var agreement = await db.RentalAgreements.AsNoTracking().FirstOrDefaultAsync(a => a.Id == configuration.RentalAgreementId, cancellationToken)
                        ?? throw new NotFoundException(nameof(RentalAgreement), configuration.RentalAgreementId);
        var chargeType = await db.ChargeTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == configuration.ChargeTypeId, cancellationToken)
                         ?? throw new NotFoundException(nameof(ChargeType), configuration.ChargeTypeId);

        if (!chargeType.IsActive)
        {
            throw new BusinessRuleException($"Charge type '{chargeType.Name}' is disabled.");
        }

        if (configuration.EffectiveFrom < agreement.AgreementStartDate ||
            (agreement.EffectiveEndDate is { } end && configuration.EffectiveFrom > end))
        {
            throw new BusinessRuleException("The configuration must start within the agreement period.");
        }

        switch (chargeType.CalculationMethod)
        {
            case CalculationMethod.FixedMonthlyAmount when configuration.FixedAmount is null:
                throw new BusinessRuleException("A fixed amount is required for this charge type.");
            case CalculationMethod.AreaBased when configuration.RatePerSquareFoot is null:
                throw new BusinessRuleException("A rate per square foot is required for area-based charges.");
            case CalculationMethod.AreaBased when (configuration.AreaInSquareFeet ?? agreement.AreaInSquareFeet) <= 0:
                throw new BusinessRuleException("Area-based charges need an area on the configuration or the agreement.");
            case CalculationMethod.FormulaBased:
                throw new BusinessRuleException("Formula-based charges are reserved for a future release.");
        }

        if (!configuration.IsActive)
        {
            return;
        }

        var others = await db.TenantChargeConfigurations.AsNoTracking()
            .Where(c => c.RentalAgreementId == configuration.RentalAgreementId && c.ChargeTypeId == configuration.ChargeTypeId &&
                        c.Id != configuration.Id && c.IsActive)
            .ToListAsync(cancellationToken);
        if (others.Any(c => c.Overlaps(configuration.EffectiveFrom, configuration.EffectiveTo)))
        {
            throw new ConflictException(
                $"Another active '{chargeType.Name}' configuration overlaps these dates. End the existing configuration before the new one starts.");
        }
    }

    private static void Apply(TenantChargeConfiguration configuration, ChargeConfigurationRequest request)
    {
        configuration.BillingFrequency = Enum.Parse<BillingFrequency>(request.BillingFrequency, true);
        configuration.FixedAmount = request.FixedAmount;
        configuration.RatePerSquareFoot = request.RatePerSquareFoot;
        configuration.AreaInSquareFeet = request.AreaInSquareFeet;
        configuration.MinimumCharge = request.MinimumCharge;
        configuration.TaxApplicable = request.TaxApplicable;
        configuration.CgstRate = request.TaxApplicable ? request.CgstRate : 0;
        configuration.SgstRate = request.TaxApplicable ? request.SgstRate : 0;
        configuration.IgstRate = request.TaxApplicable ? request.IgstRate : 0;
        configuration.InvoiceMode = Enum.Parse<InvoiceMode>(request.InvoiceMode, true);
        configuration.EffectiveFrom = request.EffectiveFrom;
        configuration.EffectiveTo = request.EffectiveTo;
        configuration.IsAutoBillEnabled = request.IsAutoBillEnabled;
        configuration.LineDescription = HotelMapping.Clean(request.LineDescription);
    }

    private async Task<TenantChargeConfiguration> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.TenantChargeConfigurations.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
        ?? throw new NotFoundException(nameof(TenantChargeConfiguration), id);

    private static readonly System.Linq.Expressions.Expression<Func<TenantChargeConfiguration, ChargeConfigurationResponse>> Projection = c =>
        new ChargeConfigurationResponse
        {
            Id = c.Id,
            RentalAgreementId = c.RentalAgreementId,
            AgreementNumber = c.RentalAgreement!.AgreementNumber,
            ChargeTypeId = c.ChargeTypeId,
            ChargeTypeCode = c.ChargeType!.Code,
            ChargeTypeName = c.ChargeType!.Name,
            CalculationMethod = c.ChargeType!.CalculationMethod.ToString(),
            BillingFrequency = c.BillingFrequency.ToString(),
            FixedAmount = c.FixedAmount,
            RatePerSquareFoot = c.RatePerSquareFoot,
            AreaInSquareFeet = c.AreaInSquareFeet,
            MinimumCharge = c.MinimumCharge,
            TaxApplicable = c.TaxApplicable,
            CgstRate = c.CgstRate,
            SgstRate = c.SgstRate,
            IgstRate = c.IgstRate,
            InvoiceMode = c.InvoiceMode.ToString(),
            EffectiveFrom = c.EffectiveFrom,
            EffectiveTo = c.EffectiveTo,
            IsAutoBillEnabled = c.IsAutoBillEnabled,
            LineDescription = c.LineDescription,
            IsActive = c.IsActive,
            RowVersion = c.RowVersion,
        };
}
