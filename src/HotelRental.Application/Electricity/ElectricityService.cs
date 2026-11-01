using FluentValidation;
using HotelRental.Application.Abstractions;
using HotelRental.Application.Auditing;
using HotelRental.Application.Hotels;
using HotelRental.Application.Settings;
using HotelRental.Contracts.Electricity;
using HotelRental.Domain.Auditing;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Common;
using HotelRental.Domain.Documents;
using HotelRental.Domain.Electricity;
using HotelRental.Domain.Settings;
using HotelRental.Domain.Tenants;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Electricity;

public sealed class ElectricityEntryRequestValidator : AbstractValidator<ElectricityEntryRequest>
{
    public ElectricityEntryRequestValidator()
    {
        RuleFor(x => x.RentalAgreementId).NotEmpty();
        RuleFor(x => x.ChargeTypeId).NotEmpty();
        RuleFor(x => x.BillingYear).InclusiveBetween(2000, 2100);
        RuleFor(x => x.BillingMonth).InclusiveBetween(1, 12);
        RuleFor(x => x.PreviousMeterReading).GreaterThanOrEqualTo(0).PrecisionScale(14, 3, true).When(x => x.PreviousMeterReading is not null);
        RuleFor(x => x.CurrentMeterReading).GreaterThanOrEqualTo(0).PrecisionScale(14, 3, true).When(x => x.CurrentMeterReading is not null);
        RuleFor(x => x.UnitsConsumed).GreaterThanOrEqualTo(0).PrecisionScale(14, 3, true).When(x => x.UnitsConsumed is not null);
        RuleFor(x => x.RatePerUnit).GreaterThanOrEqualTo(0).PrecisionScale(12, 4, true).When(x => x.RatePerUnit is not null);
        RuleFor(x => x.FixedCharge).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true).When(x => x.FixedCharge is not null);
        RuleFor(x => x.ManualTaxableAmount).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true).When(x => x.ManualTaxableAmount is not null);
        RuleFor(x => x).Must(x => x.RatePerUnit is not null || x.ManualTaxableAmount is not null)
            .WithName("ManualTaxableAmount").WithMessage("Enter either a taxable amount or the units and rate per unit.");
        RuleFor(x => x.SourceBillNumber).MaximumLength(50);
        RuleFor(x => x.Remarks).MaximumLength(1000);
    }
}

public sealed class BulkElectricityEntryRequestValidator : AbstractValidator<BulkElectricityEntryRequest>
{
    public BulkElectricityEntryRequestValidator()
    {
        RuleFor(x => x.Entries).NotEmpty().Must(entries => entries.Count <= 500).WithMessage("At most 500 entries can be saved at once.");
        RuleForEach(x => x.Entries).SetValidator(new ElectricityEntryRequestValidator());
    }
}

public sealed class ElectricitySkipRequestValidator : AbstractValidator<ElectricitySkipRequest>
{
    public ElectricitySkipRequestValidator()
    {
        RuleFor(x => x.RentalAgreementId).NotEmpty();
        RuleFor(x => x.ChargeTypeId).NotEmpty();
        RuleFor(x => x.BillingYear).InclusiveBetween(2000, 2100);
        RuleFor(x => x.BillingMonth).InclusiveBetween(1, 12);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}

public interface IElectricityService
{
    Task<ElectricityWorkspaceResponse> GetWorkspaceAsync(Guid hotelId, int year, int month, CancellationToken cancellationToken);
    Task<ElectricityEntryResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<ElectricityEntryResponse> SaveAsync(ElectricityEntryRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<ElectricityEntryResponse>> SaveBulkAsync(BulkElectricityEntryRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<ElectricityEntryResponse>> ApproveAsync(ApproveElectricityRequest request, CancellationToken cancellationToken);
    Task<ElectricityEntryResponse> SkipAsync(ElectricitySkipRequest request, CancellationToken cancellationToken);
    Task<ElectricityEntryResponse> CancelAsync(Guid id, CancellationToken cancellationToken);
    Task<ElectricityEntryResponse> SetDocumentAsync(Guid id, Stream content, string fileName, CancellationToken cancellationToken);
    Task<DocumentContent> OpenDocumentAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed class ElectricityService(
    IApplicationDbContext db,
    ISettingsService settings,
    IAuditService auditService,
    IDocumentStorage storage,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IElectricityService
{
    public async Task<ElectricityWorkspaceResponse> GetWorkspaceAsync(Guid hotelId, int year, int month, CancellationToken cancellationToken)
    {
        var (periodStart, periodEnd) = BillingPeriod.For(year, month);
        var configurations = await db.TenantChargeConfigurations.AsNoTracking()
            .Include(c => c.ChargeType)
            .Include(c => c.RentalAgreement).ThenInclude(a => a!.Tenant)
            .Where(c => c.RentalAgreement!.HotelId == hotelId && c.IsActive && c.IsAutoBillEnabled &&
                        c.ChargeType!.RequiresMonthlyManualEntry &&
                        c.EffectiveFrom <= periodEnd && (c.EffectiveTo == null || c.EffectiveTo >= periodStart))
            .ToListAsync(cancellationToken);
        var required = configurations
            .Where(c => c.RentalAgreement!.IsBillableFor(periodStart, periodEnd) && c.IsDueIn(year, month))
            .ToList();

        var entries = await EntryQuery(db.ElectricityEntries.Where(e => e.HotelId == hotelId && e.BillingYear == year && e.BillingMonth == month &&
                                                                        e.EntryStatus != ElectricityEntryStatus.Cancelled))
            .ToListAsync(cancellationToken);
        var (previousYear, previousMonth) = BillingPeriod.Previous(year, month);
        var previousReadings = await db.ElectricityEntries.AsNoTracking()
            .Where(e => e.HotelId == hotelId && e.BillingYear == previousYear && e.BillingMonth == previousMonth &&
                        e.EntryStatus != ElectricityEntryStatus.Cancelled && e.CurrentMeterReading != null)
            .Select(e => new { e.RentalAgreementId, e.ChargeTypeId, e.CurrentMeterReading })
            .ToListAsync(cancellationToken);

        var rows = new List<ElectricityWorkspaceRow>();
        foreach (var configuration in required)
        {
            var agreement = configuration.RentalAgreement!;
            var entry = entries.FirstOrDefault(e => e.RentalAgreementId == agreement.Id && e.ChargeTypeId == configuration.ChargeTypeId);
            rows.Add(new ElectricityWorkspaceRow
            {
                HotelId = hotelId,
                TenantId = agreement.TenantId,
                TenantName = agreement.Tenant!.DisplayName,
                RentalAgreementId = agreement.Id,
                AgreementNumber = agreement.AgreementNumber,
                ShopOrUnitNumber = agreement.ShopOrUnitNumber,
                ChargeTypeId = configuration.ChargeTypeId,
                ChargeTypeName = configuration.ChargeType!.Name,
                Status = entry?.EntryStatus ?? nameof(ElectricityEntryStatus.Pending),
                ConfigurationIssue = !agreement.Tenant.IsActive ? "Tenant is disabled; no invoice will be generated."
                    : !configuration.ChargeType.IsActive ? "Charge type is disabled."
                    : null,
                LastMonthReading = previousReadings.FirstOrDefault(r => r.RentalAgreementId == agreement.Id && r.ChargeTypeId == configuration.ChargeTypeId)
                    ?.CurrentMeterReading,
                Entry = entry,
            });
        }

        foreach (var orphan in entries.Where(e => rows.All(r => r.Entry?.Id != e.Id)))
        {
            rows.Add(new ElectricityWorkspaceRow
            {
                HotelId = hotelId,
                TenantId = orphan.TenantId,
                TenantName = orphan.TenantName,
                RentalAgreementId = orphan.RentalAgreementId,
                AgreementNumber = orphan.AgreementNumber,
                ShopOrUnitNumber = orphan.ShopOrUnitNumber,
                ChargeTypeId = orphan.ChargeTypeId,
                ChargeTypeName = orphan.ChargeTypeName,
                Status = orphan.EntryStatus,
                ConfigurationIssue = "No active, billable charge configuration for this month.",
                Entry = orphan,
            });
        }

        rows = rows.OrderBy(r => r.TenantName).ThenBy(r => r.ShopOrUnitNumber).ToList();
        var valid = rows.Where(r => r.ConfigurationIssue is null).ToList();
        var summary = new ElectricitySummary(
            Required: valid.Count,
            Completed: valid.Count(r => r.Status is nameof(ElectricityEntryStatus.Entered) or nameof(ElectricityEntryStatus.Approved)
                or nameof(ElectricityEntryStatus.IncludedInInvoice)),
            Pending: valid.Count(r => r.Status == nameof(ElectricityEntryStatus.Pending)),
            Entered: valid.Count(r => r.Status == nameof(ElectricityEntryStatus.Entered)),
            Approved: valid.Count(r => r.Status is nameof(ElectricityEntryStatus.Approved) or nameof(ElectricityEntryStatus.IncludedInInvoice)),
            Skipped: valid.Count(r => r.Status == nameof(ElectricityEntryStatus.Skipped)),
            Invalid: rows.Count - valid.Count);
        return new ElectricityWorkspaceResponse(year, month, summary, rows);
    }

    public async Task<ElectricityEntryResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await EntryQuery().FirstOrDefaultAsync(e => e.Id == id, cancellationToken) ?? throw new NotFoundException(nameof(ElectricityEntry), id);

    public async Task<ElectricityEntryResponse> SaveAsync(ElectricityEntryRequest request, CancellationToken cancellationToken)
    {
        var autoApprove = !await settings.GetBoolAsync(SettingKeys.RequireElectricityApproval, cancellationToken);
        var entry = await StageAsync(request, autoApprove, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(entry.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<ElectricityEntryResponse>> SaveBulkAsync(BulkElectricityEntryRequest request, CancellationToken cancellationToken)
    {
        var autoApprove = !await settings.GetBoolAsync(SettingKeys.RequireElectricityApproval, cancellationToken);
        var duplicates = request.Entries.GroupBy(e => (e.RentalAgreementId, e.ChargeTypeId, e.BillingYear, e.BillingMonth)).Where(g => g.Count() > 1);
        if (duplicates.Any())
        {
            throw new BusinessRuleException("The same agreement, charge type and month appears more than once.");
        }

        var ids = new List<Guid>();
        for (var index = 0; index < request.Entries.Count; index++)
        {
            try
            {
                ids.Add((await StageAsync(request.Entries[index], autoApprove, cancellationToken)).Id);
            }
            catch (DomainException exception) when (exception is BusinessRuleException or NotFoundException)
            {
                throw new BusinessRuleException($"Row {index + 1}: {exception.Message}");
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return await EntryQuery().Where(e => ids.Contains(e.Id)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ElectricityEntryResponse>> ApproveAsync(ApproveElectricityRequest request, CancellationToken cancellationToken)
    {
        var entries = await db.ElectricityEntries.Where(e => request.EntryIds.Contains(e.Id)).ToListAsync(cancellationToken);
        if (entries.Count != request.EntryIds.Distinct().Count())
        {
            throw new NotFoundException(nameof(ElectricityEntry), string.Join(", ", request.EntryIds.Except(entries.Select(e => e.Id))));
        }

        var notReady = entries.Where(e => e.EntryStatus != ElectricityEntryStatus.Entered).ToList();
        if (notReady.Count > 0)
        {
            throw new BusinessRuleException($"Only entered amounts can be approved; {notReady.Count} selected entries are {string.Join(", ", notReady.Select(e => e.EntryStatus).Distinct())}.");
        }

        var now = timeProvider.GetUtcNow();
        foreach (var entry in entries)
        {
            entry.EntryStatus = ElectricityEntryStatus.Approved;
            entry.ApprovedAt = now;
            entry.ApprovedBy = currentUser.UserName;
            auditService.Add(new AuditEvent(nameof(ElectricityEntry), entry.Id.ToString(), AuditActions.ElectricityApproval,
                NewValues: new { entry.BillingYear, entry.BillingMonth, entry.ManualTaxableAmount }));
        }

        await db.SaveChangesAsync(cancellationToken);
        return await EntryQuery().Where(e => request.EntryIds.Contains(e.Id)).ToListAsync(cancellationToken);
    }

    public async Task<ElectricityEntryResponse> SkipAsync(ElectricitySkipRequest request, CancellationToken cancellationToken)
    {
        var agreement = await LoadAgreementAsync(request.RentalAgreementId, cancellationToken);
        var entry = await FindOpenEntryAsync(request.RentalAgreementId, request.ChargeTypeId, request.BillingYear, request.BillingMonth, cancellationToken);
        if (entry is null)
        {
            entry = NewEntry(agreement, request.ChargeTypeId, request.BillingYear, request.BillingMonth);
            db.ElectricityEntries.Add(entry);
        }

        EnsureEditable(entry);
        entry.EntryStatus = ElectricityEntryStatus.Skipped;
        entry.SkipReason = request.Reason.Trim();
        entry.ApprovedAt = null;
        entry.ApprovedBy = null;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(entry.Id, cancellationToken);
    }

    public async Task<ElectricityEntryResponse> CancelAsync(Guid id, CancellationToken cancellationToken)
    {
        var entry = await FindAsync(id, cancellationToken);
        EnsureEditable(entry);
        entry.EntryStatus = ElectricityEntryStatus.Cancelled;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<ElectricityEntryResponse> SetDocumentAsync(Guid id, Stream content, string fileName, CancellationToken cancellationToken)
    {
        var entry = await FindAsync(id, cancellationToken);
        var document = await storage.SaveAsync(content, fileName, DocumentCategory.ElectricityBill, nameof(ElectricityEntry), id, cancellationToken);
        entry.SourceDocumentPath = document.StorageKey;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<DocumentContent> OpenDocumentAsync(Guid id, CancellationToken cancellationToken)
    {
        var entry = await db.ElectricityEntries.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
                    ?? throw new NotFoundException(nameof(ElectricityEntry), id);
        return entry.SourceDocumentPath is { } path
            ? storage.Open(path, $"electricity-{entry.BillingYear}-{entry.BillingMonth:00}{Path.GetExtension(path)}")
            : throw new NotFoundException("Electricity bill document", id);
    }

    private async Task<ElectricityEntry> StageAsync(ElectricityEntryRequest request, bool autoApprove, CancellationToken cancellationToken)
    {
        var agreement = await LoadAgreementAsync(request.RentalAgreementId, cancellationToken);
        var (periodStart, periodEnd) = BillingPeriod.For(request.BillingYear, request.BillingMonth);
        if (agreement.BillingStartDate > periodEnd)
        {
            throw new BusinessRuleException($"Billing for agreement {agreement.AgreementNumber} starts on {agreement.BillingStartDate:dd-MMM-yyyy}; no entry is needed for earlier months.");
        }

        var configured = await db.TenantChargeConfigurations.AnyAsync(c =>
            c.RentalAgreementId == agreement.Id && c.ChargeTypeId == request.ChargeTypeId && c.IsActive &&
            c.ChargeType!.RequiresMonthlyManualEntry &&
            c.EffectiveFrom <= periodEnd && (c.EffectiveTo == null || c.EffectiveTo >= periodStart), cancellationToken);
        if (!configured)
        {
            throw new BusinessRuleException($"Agreement {agreement.AgreementNumber} has no active monthly-entry charge configuration for this charge type and month.");
        }

        var entry = await FindOpenEntryAsync(agreement.Id, request.ChargeTypeId, request.BillingYear, request.BillingMonth, cancellationToken);
        if (entry is null)
        {
            entry = NewEntry(agreement, request.ChargeTypeId, request.BillingYear, request.BillingMonth);
            db.ElectricityEntries.Add(entry);
        }

        EnsureEditable(entry);
        entry.ApplyAmounts(request.PreviousMeterReading, request.CurrentMeterReading, request.UnitsConsumed, request.RatePerUnit,
            request.FixedCharge, request.ManualTaxableAmount);
        entry.SourceBillNumber = HotelMapping.Clean(request.SourceBillNumber);
        entry.SourceBillDate = request.SourceBillDate;
        entry.Remarks = HotelMapping.Clean(request.Remarks);
        entry.SkipReason = null;

        var now = timeProvider.GetUtcNow();
        entry.EntryStatus = autoApprove ? ElectricityEntryStatus.Approved : ElectricityEntryStatus.Entered;
        entry.EnteredAt = now;
        entry.EnteredBy = currentUser.UserName;
        entry.ApprovedAt = autoApprove ? now : null;
        entry.ApprovedBy = autoApprove ? currentUser.UserName : null;
        return entry;
    }

    private static ElectricityEntry NewEntry(RentalAgreement agreement, Guid chargeTypeId, int year, int month) => new()
    {
        HotelId = agreement.HotelId,
        TenantId = agreement.TenantId,
        RentalAgreementId = agreement.Id,
        ChargeTypeId = chargeTypeId,
        BillingYear = year,
        BillingMonth = month,
    };

    private static void EnsureEditable(ElectricityEntry entry)
    {
        if (entry.EntryStatus == ElectricityEntryStatus.IncludedInInvoice)
        {
            throw new BusinessRuleException("This entry is already invoiced. Correct it with a credit or debit note.");
        }

        if (entry.EntryStatus == ElectricityEntryStatus.Cancelled)
        {
            throw new BusinessRuleException("This entry is cancelled.");
        }
    }

    private async Task<RentalAgreement> LoadAgreementAsync(Guid id, CancellationToken cancellationToken) =>
        await db.RentalAgreements.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
        ?? throw new NotFoundException(nameof(RentalAgreement), id);

    private Task<ElectricityEntry?> FindOpenEntryAsync(Guid agreementId, Guid chargeTypeId, int year, int month, CancellationToken cancellationToken) =>
        db.ElectricityEntries.FirstOrDefaultAsync(e => e.RentalAgreementId == agreementId && e.ChargeTypeId == chargeTypeId &&
                                                       e.BillingYear == year && e.BillingMonth == month &&
                                                       e.EntryStatus != ElectricityEntryStatus.Cancelled, cancellationToken);

    private async Task<ElectricityEntry> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.ElectricityEntries.FirstOrDefaultAsync(e => e.Id == id, cancellationToken) ?? throw new NotFoundException(nameof(ElectricityEntry), id);

    private IQueryable<ElectricityEntryResponse> EntryQuery(IQueryable<ElectricityEntry>? source = null) =>
        from e in (source ?? db.ElectricityEntries).AsNoTracking()
        join a in db.RentalAgreements.IgnoreQueryFilters() on e.RentalAgreementId equals a.Id
        join t in db.Tenants.IgnoreQueryFilters() on e.TenantId equals t.Id
        join c in db.ChargeTypes.IgnoreQueryFilters() on e.ChargeTypeId equals c.Id
        select new ElectricityEntryResponse
        {
            Id = e.Id,
            HotelId = e.HotelId,
            TenantId = e.TenantId,
            TenantName = t.DisplayName,
            RentalAgreementId = e.RentalAgreementId,
            AgreementNumber = a.AgreementNumber,
            ShopOrUnitNumber = a.ShopOrUnitNumber,
            ChargeTypeId = e.ChargeTypeId,
            ChargeTypeName = c.Name,
            BillingYear = e.BillingYear,
            BillingMonth = e.BillingMonth,
            PreviousMeterReading = e.PreviousMeterReading,
            CurrentMeterReading = e.CurrentMeterReading,
            UnitsConsumed = e.UnitsConsumed,
            RatePerUnit = e.RatePerUnit,
            FixedCharge = e.FixedCharge,
            ManualTaxableAmount = e.ManualTaxableAmount,
            SourceBillNumber = e.SourceBillNumber,
            SourceBillDate = e.SourceBillDate,
            HasSourceDocument = e.SourceDocumentPath != null,
            EntryStatus = e.EntryStatus.ToString(),
            Remarks = e.Remarks,
            SkipReason = e.SkipReason,
            EnteredAt = e.EnteredAt,
            EnteredBy = e.EnteredBy,
            ApprovedAt = e.ApprovedAt,
            ApprovedBy = e.ApprovedBy,
            InvoiceId = e.InvoiceId,
        };
}
