using System.Globalization;
using HotelRental.Application.Abstractions;
using HotelRental.Application.Settings;
using HotelRental.Application.Tenants;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Common;
using HotelRental.Domain.Electricity;
using HotelRental.Domain.Invoices;
using HotelRental.Domain.Settings;
using HotelRental.Domain.Tenants;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Billing;

internal static class PlanStatus
{
    public const string Ready = "Ready";
    public const string AlreadyInvoiced = "AlreadyInvoiced";
    public const string Skipped = "Skipped";
    public const string Held = "Held";
    public const string Error = "Error";
}

internal sealed record PlannedLine(
    Guid ChargeTypeId, string Description, string? SacCode, decimal Quantity, string Unit, decimal Rate, bool TaxApplicable,
    LineAmounts Amounts, int DisplayOrder, Guid? ElectricityEntryId);

internal sealed class PlannedInvoice
{
    public required RentalAgreement Agreement { get; init; }
    public required InvoiceCategory Category { get; init; }
    public Guid? ChargeTypeId { get; init; }
    public required string UnitKey { get; init; }
    public required string ChargeDescription { get; init; }
    public List<PlannedLine> Lines { get; } = [];
    public string Status { get; set; } = PlanStatus.Ready;
    public string? Message { get; set; }
    public string? ExistingInvoiceNumber { get; set; }
    public bool RequiresManualEntry { get; set; }

    /// <summary>Skipped or held because data is missing; the run is flagged for follow-up.</summary>
    public bool RequiresAction { get; set; }
}

internal sealed record BillingPlan(int Year, int Month, IReadOnlyList<PlannedInvoice> Invoices, IReadOnlyList<string> Warnings);

/// <summary>Determines which invoices are due for a month; never writes to the database.</summary>
internal sealed class BillingPlanner(IApplicationDbContext db, ISettingsService settings)
{
    public async Task<BillingPlan> PlanAsync(int year, int month, Guid? hotelId, Guid? tenantId, Guid? agreementId, string? unitKey,
        bool ignoreExistingInvoices, CancellationToken cancellationToken)
    {
        var (start, end) = BillingPeriod.For(year, month);
        var monthName = start.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        var agreementsQuery = db.RentalAgreements.AsNoTracking()
            .Include(a => a.Hotel)
            .Include(a => a.Tenant)
            .Where(a => a.IsActive && a.IsAutoInvoiceEnabled && a.Hotel!.IsActive && a.Tenant!.IsActive &&
                        a.BillingStartDate <= end && a.AgreementStartDate <= end &&
                        (a.AgreementEndDate == null || a.AgreementEndDate >= start) &&
                        (a.TerminationDate == null || a.TerminationDate >= start));
        if (hotelId is { } hotel)
        {
            agreementsQuery = agreementsQuery.Where(a => a.HotelId == hotel);
        }

        if (tenantId is { } tenant)
        {
            agreementsQuery = agreementsQuery.Where(a => a.TenantId == tenant);
        }

        if (agreementId is { } agreementFilter)
        {
            agreementsQuery = agreementsQuery.Where(a => a.Id == agreementFilter);
        }

        var agreements = await agreementsQuery.OrderBy(a => a.Hotel!.DisplayName).ThenBy(a => a.Tenant!.DisplayName)
            .ThenBy(a => a.AgreementNumber).ToListAsync(cancellationToken);
        var agreementIds = agreements.Select(a => a.Id).ToList();

        var configurations = await db.TenantChargeConfigurations.AsNoTracking()
            .Include(c => c.ChargeType)
            .Where(c => agreementIds.Contains(c.RentalAgreementId) && c.IsActive && c.IsAutoBillEnabled && c.ChargeType!.IsActive &&
                        c.EffectiveFrom <= end && (c.EffectiveTo == null || c.EffectiveTo >= start))
            .ToListAsync(cancellationToken);
        var entries = await db.ElectricityEntries.AsNoTracking()
            .Where(e => agreementIds.Contains(e.RentalAgreementId) && e.BillingYear == year && e.BillingMonth == month &&
                        e.EntryStatus != ElectricityEntryStatus.Cancelled)
            .ToListAsync(cancellationToken);
        var existing = ignoreExistingInvoices
            ? []
            : await db.Invoices.AsNoTracking()
                .Where(i => i.RentalAgreementId != null && agreementIds.Contains(i.RentalAgreementId.Value) &&
                            i.BillingYear == year && i.BillingMonth == month &&
                            i.InvoiceStatus != InvoiceStatus.Cancelled && i.InvoiceStatus != InvoiceStatus.Replaced &&
                            i.InvoiceCategory != InvoiceCategory.CreditNote && i.InvoiceCategory != InvoiceCategory.DebitNote)
                .Select(i => new { i.RentalAgreementId, i.BillingUnitKey, i.InvoiceNumber })
                .ToListAsync(cancellationToken);
        var policy = await settings.GetMissingElectricityPolicyAsync(cancellationToken);
        var requireApproval = await settings.GetBoolAsync(SettingKeys.RequireElectricityApproval, cancellationToken);

        var plans = new List<PlannedInvoice>();
        var warnings = new List<string>();
        var hotelsWithoutBank = await HotelsWithoutDefaultBankAsync(agreements.Select(a => a.HotelId).Distinct().ToList(), start, cancellationToken);
        warnings.AddRange(hotelsWithoutBank.Select(name => $"Hotel '{name}' has no active default bank account; invoices will omit bank and UPI details."));

        foreach (var agreement in agreements)
        {
            if (RentalAgreementService.TaxModeWarning(agreement.Hotel!.StateCode, agreement.Tenant!.StateCode, agreement.Tenant.IsIgstApplicable) is { } taxWarning)
            {
                warnings.Add($"{agreement.Tenant.DisplayName} ({agreement.AgreementNumber}): {taxWarning}");
            }

            if (agreement.RentEscalationApplicable && agreement.NextEscalationDate is { } escalation && escalation <= end)
            {
                warnings.Add($"{agreement.Tenant.DisplayName} ({agreement.AgreementNumber}): rent escalation was due on {escalation:dd-MMM-yyyy}. Update the rent configuration if it applies.");
            }

            var agreementConfigurations = configurations
                .Where(c => c.RentalAgreementId == agreement.Id && c.IsDueIn(year, month))
                .OrderBy(c => c.ChargeType!.DisplayOrder)
                .ToList();
            if (unitKey is not null)
            {
                agreementConfigurations = agreementConfigurations
                    .Where(c => (c.InvoiceMode == InvoiceMode.ConsolidatedInvoice ? Invoice.ConsolidatedUnitKey : c.ChargeType!.Code) == unitKey)
                    .ToList();
            }

            if (agreementConfigurations.Count == 0)
            {
                plans.Add(new PlannedInvoice
                {
                    Agreement = agreement,
                    Category = InvoiceCategory.OtherCharges,
                    UnitKey = "NONE",
                    ChargeDescription = "No charges",
                    Status = PlanStatus.Skipped,
                    Message = $"No active charge configuration is due for {monthName}.",
                });
                continue;
            }

            var agreementPlans = new List<PlannedInvoice>();
            PlannedInvoice? consolidated = null;
            string? holdReason = null;
            var order = 0;

            foreach (var configuration in agreementConfigurations)
            {
                var chargeType = configuration.ChargeType!;
                PlannedInvoice plan;
                if (configuration.InvoiceMode == InvoiceMode.SeparateInvoice)
                {
                    plan = new PlannedInvoice
                    {
                        Agreement = agreement,
                        Category = chargeType.InvoiceCategory,
                        ChargeTypeId = chargeType.Id,
                        UnitKey = chargeType.Code,
                        ChargeDescription = chargeType.Name,
                    };
                    agreementPlans.Add(plan);
                }
                else
                {
                    if (consolidated is null)
                    {
                        consolidated = new PlannedInvoice
                        {
                            Agreement = agreement,
                            Category = InvoiceCategory.Consolidated,
                            UnitKey = Invoice.ConsolidatedUnitKey,
                            ChargeDescription = "Consolidated charges",
                        };
                        agreementPlans.Add(consolidated);
                    }

                    plan = consolidated;
                }

                order++;
                var description = configuration.LineDescription ?? $"{chargeType.Name} for {monthName}";
                if (chargeType.CalculationMethod is CalculationMethod.MeterBased or CalculationMethod.ManualMonthlyAmount)
                {
                    plan.RequiresManualEntry = true;
                    var entry = entries.FirstOrDefault(e => e.RentalAgreementId == agreement.Id && e.ChargeTypeId == chargeType.Id);
                    var usable = entry is not null &&
                                 (entry.EntryStatus is ElectricityEntryStatus.Approved or ElectricityEntryStatus.IncludedInInvoice ||
                                  (!requireApproval && entry.EntryStatus == ElectricityEntryStatus.Entered));
                    if (entry?.EntryStatus == ElectricityEntryStatus.Skipped)
                    {
                        MarkSkipped(plan, $"{chargeType.Name} skipped for {monthName}: {entry.SkipReason}");
                        continue;
                    }

                    if (!usable)
                    {
                        plan.RequiresAction = true;
                        var state = entry is null ? "not entered" : $"{entry.EntryStatus.ToString().ToLowerInvariant()}, not approved";
                        var reason = $"{chargeType.Name} for {monthName} is {state}.";
                        if (policy == MissingElectricityPolicy.HoldTenant)
                        {
                            holdReason ??= $"Held: {reason} Policy holds all invoices for the tenant until it is completed.";
                        }
                        else if (plan == consolidated)
                        {
                            holdReason ??= $"Held: {reason} A consolidated invoice cannot be issued without it.";
                        }
                        else
                        {
                            MarkSkipped(plan, $"Skipped: {reason} Generate it after the entry is approved.");
                        }

                        continue;
                    }

                    if (entry!.ManualTaxableAmount <= 0)
                    {
                        MarkSkipped(plan, $"{chargeType.Name} for {monthName} has a zero amount.");
                        continue;
                    }

                    var detail = entry.UnitsConsumed is { } units && entry.RatePerUnit is { } rate
                        ? $" ({units:0.###} units @ {rate:0.####}{(entry.FixedCharge is > 0 ? $" + fixed {entry.FixedCharge:0.00}" : string.Empty)})"
                        : string.Empty;
                    plan.Lines.Add(new PlannedLine(chargeType.Id, description + detail, chargeType.SacCode,
                        entry.UnitsConsumed ?? 1, entry.UnitsConsumed is null ? "Month" : "Units",
                        entry.UnitsConsumed is null ? entry.ManualTaxableAmount : entry.RatePerUnit ?? 0, configuration.TaxApplicable,
                        TaxCalculator.Calculate(entry.ManualTaxableAmount, configuration.TaxApplicable, agreement.Tenant.IsIgstApplicable, configuration.Rates),
                        order, entry.Id));
                    continue;
                }

                try
                {
                    var quantity = ChargeCalculator.Calculate(configuration, chargeType.CalculationMethod, agreement.AreaInSquareFeet);
                    if (quantity.TaxableAmount <= 0)
                    {
                        MarkSkipped(plan, $"{chargeType.Name} has a zero amount.");
                        continue;
                    }

                    plan.Lines.Add(new PlannedLine(chargeType.Id, description, chargeType.SacCode, quantity.Quantity, quantity.Unit, quantity.Rate,
                        configuration.TaxApplicable,
                        TaxCalculator.Calculate(quantity.TaxableAmount, configuration.TaxApplicable, agreement.Tenant.IsIgstApplicable, configuration.Rates),
                        order, null));
                }
                catch (BusinessRuleException exception)
                {
                    plan.Status = PlanStatus.Error;
                    plan.Message = exception.Message;
                }
            }

            foreach (var plan in agreementPlans)
            {
                if (holdReason is not null)
                {
                    plan.Status = PlanStatus.Held;
                    plan.Message = holdReason;
                    plan.RequiresAction = true;
                }
                else if (plan.Status == PlanStatus.Ready && plan.Lines.Count == 0)
                {
                    plan.Status = PlanStatus.Skipped;
                    plan.Message ??= "Nothing to invoice.";
                }

                if (existing.FirstOrDefault(i => i.RentalAgreementId == agreement.Id && i.BillingUnitKey == plan.UnitKey) is { } invoice)
                {
                    plan.Status = PlanStatus.AlreadyInvoiced;
                    plan.ExistingInvoiceNumber = invoice.InvoiceNumber;
                    plan.Message = $"Invoice {invoice.InvoiceNumber} already exists for {monthName}.";
                }
            }

            plans.AddRange(agreementPlans);
        }

        return new BillingPlan(year, month, plans, warnings.Distinct().ToList());
    }

    private static void MarkSkipped(PlannedInvoice plan, string message)
    {
        if (plan.Category == InvoiceCategory.Consolidated)
        {
            plan.Message = string.IsNullOrEmpty(plan.Message) ? message : $"{plan.Message} {message}";
            return;
        }

        plan.Status = PlanStatus.Skipped;
        plan.Message = message;
    }

    private async Task<List<string>> HotelsWithoutDefaultBankAsync(List<Guid> hotelIds, DateOnly date, CancellationToken cancellationToken)
    {
        var withBank = await db.HotelBankAccounts.AsNoTracking()
            .Where(b => hotelIds.Contains(b.HotelId) && b.IsActive && b.IsDefaultForInvoice &&
                        b.EffectiveFrom <= date && (b.EffectiveTo == null || b.EffectiveTo >= date))
            .Select(b => b.HotelId)
            .ToListAsync(cancellationToken);
        return await db.Hotels.AsNoTracking()
            .Where(h => hotelIds.Contains(h.Id) && !withBank.Contains(h.Id))
            .Select(h => h.DisplayName)
            .ToListAsync(cancellationToken);
    }
}
