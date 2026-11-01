using HotelRental.Application.Abstractions;
using HotelRental.Application.Auditing;
using HotelRental.Application.Common;
using HotelRental.Application.Hotels;
using HotelRental.Application.Security;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Tenants;
using HotelRental.Domain.Common;
using HotelRental.Domain.Documents;
using HotelRental.Domain.Hotels;
using HotelRental.Domain.Tenants;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Tenants;

public interface IRentalAgreementService
{
    Task<PagedResult<RentalAgreementResponse>> SearchAsync(RentalAgreementQuery query, CancellationToken cancellationToken);
    Task<RentalAgreementResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<RentalAgreementResponse> CreateAsync(RentalAgreementRequest request, CancellationToken cancellationToken);
    Task<RentalAgreementResponse> UpdateAsync(Guid id, RentalAgreementRequest request, CancellationToken cancellationToken);
    Task<RentalAgreementResponse> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken);
    Task<RentalAgreementResponse> TerminateAsync(Guid id, TerminateAgreementRequest request, CancellationToken cancellationToken);
    Task<RentalAgreementResponse> RenewAsync(Guid id, RenewAgreementRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
    Task<RentalAgreementResponse> SetDocumentAsync(Guid id, Stream content, string fileName, CancellationToken cancellationToken);
    Task<DocumentContent> OpenDocumentAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed class RentalAgreementService(
    IApplicationDbContext db,
    IDocumentStorage storage,
    ICurrentUser currentUser,
    IAuditService auditService,
    TimeProvider timeProvider,
    IEnumerable<IAgreementRenewalHandler> renewalHandlers) : IRentalAgreementService
{
    public async Task<PagedResult<RentalAgreementResponse>> SearchAsync(RentalAgreementQuery query, CancellationToken cancellationToken)
    {
        var agreements = db.RentalAgreements.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            agreements = agreements.Where(a => a.AgreementNumber.ToLower().Contains(term) || a.ShopOrUnitNumber.ToLower().Contains(term) ||
                                               a.RentalLocationName.ToLower().Contains(term) ||
                                               a.Tenant!.DisplayName.ToLower().Contains(term));
        }

        if (query.HotelId is { } hotelId)
        {
            agreements = agreements.Where(a => a.HotelId == hotelId);
        }

        if (query.TenantId is { } tenantId)
        {
            agreements = agreements.Where(a => a.TenantId == tenantId);
        }

        if (query.IsActive is { } isActive)
        {
            agreements = agreements.Where(a => a.IsActive == isActive);
        }

        var today = Today();
        agreements = query.Status?.ToLowerInvariant() switch
        {
            "current" => agreements.Where(a => (a.TerminationDate == null || a.TerminationDate >= today) &&
                                               (a.AgreementEndDate == null || a.AgreementEndDate >= today)),
            "terminated" => agreements.Where(a => a.TerminationDate != null && a.TerminationDate < today),
            "expired" => agreements.Where(a => a.TerminationDate == null && a.AgreementEndDate != null && a.AgreementEndDate < today),
            _ => agreements,
        };

        agreements = query.SortBy?.ToLowerInvariant() switch
        {
            "agreementnumber" => agreements.OrderByKey(a => a.AgreementNumber, query.Descending),
            "tenant" => agreements.OrderByKey(a => a.Tenant!.DisplayName, query.Descending),
            "unit" => agreements.OrderByKey(a => a.ShopOrUnitNumber, query.Descending),
            "monthlyrent" => agreements.OrderByKey(a => a.MonthlyRentAmount, query.Descending),
            _ => agreements.OrderByKey(a => a.AgreementStartDate, !query.Descending),
        };

        return WithWarnings(await agreements.Select(Projection).ToPagedResultAsync(query, cancellationToken));
    }

    public async Task<RentalAgreementResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var response = await db.RentalAgreements.AsNoTracking().Where(a => a.Id == id).Select(Projection).FirstOrDefaultAsync(cancellationToken)
                       ?? throw new NotFoundException(nameof(RentalAgreement), id);
        return WithWarning(response);
    }

    public async Task<RentalAgreementResponse> CreateAsync(RentalAgreementRequest request, CancellationToken cancellationToken)
    {
        await EnsureReferencesAsync(request.HotelId, request.TenantId, cancellationToken);
        var agreement = new RentalAgreement
        {
            HotelId = request.HotelId,
            TenantId = request.TenantId,
            AgreementNumber = string.Empty,
            RentalLocationName = string.Empty,
            ShopOrUnitNumber = string.Empty,
        };
        Apply(agreement, request);
        await EnsureUniqueNumberAsync(agreement.AgreementNumber, null, cancellationToken);
        await EnsureNoOverlapAsync(agreement, request, cancellationToken);
        db.RentalAgreements.Add(agreement);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(agreement.Id, cancellationToken);
    }

    public async Task<RentalAgreementResponse> UpdateAsync(Guid id, RentalAgreementRequest request, CancellationToken cancellationToken)
    {
        var agreement = await FindAsync(id, cancellationToken);
        db.Entry(agreement).Property(a => a.RowVersion).OriginalValue = request.RowVersion;
        if (request.HotelId != agreement.HotelId || request.TenantId != agreement.TenantId)
        {
            throw new BusinessRuleException("The hotel and tenant of an agreement cannot be changed. Terminate it and create a new agreement.");
        }

        Apply(agreement, request);
        await EnsureUniqueNumberAsync(agreement.AgreementNumber, id, cancellationToken);
        await EnsureNoOverlapAsync(agreement, request, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<RentalAgreementResponse> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var agreement = await FindAsync(id, cancellationToken);
        if (isActive && agreement.IsUnitExclusive)
        {
            agreement.IsActive = true;
            await EnsureNoOverlapAsync(agreement, null, cancellationToken);
        }

        agreement.IsActive = isActive;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<RentalAgreementResponse> TerminateAsync(Guid id, TerminateAgreementRequest request, CancellationToken cancellationToken)
    {
        var agreement = await FindAsync(id, cancellationToken);
        if (agreement.TerminationDate is not null)
        {
            throw new BusinessRuleException($"The agreement was already terminated on {agreement.TerminationDate:yyyy-MM-dd}.");
        }

        if (request.TerminationDate < agreement.AgreementStartDate)
        {
            throw new BusinessRuleException("The termination date cannot be before the agreement start date.");
        }

        agreement.TerminationDate = request.TerminationDate;
        agreement.TerminationReason = request.Reason.Trim();
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<RentalAgreementResponse> RenewAsync(Guid id, RenewAgreementRequest request, CancellationToken cancellationToken)
    {
        var current = await FindAsync(id, cancellationToken);
        if (request.AgreementStartDate <= current.AgreementStartDate)
        {
            throw new BusinessRuleException("The renewal must start after the current agreement started.");
        }

        var renewal = new RentalAgreement
        {
            HotelId = current.HotelId,
            TenantId = current.TenantId,
            AgreementNumber = request.AgreementNumber.Trim().ToUpperInvariant(),
            RentalLocationName = current.RentalLocationName,
            ShopOrUnitNumber = current.ShopOrUnitNumber,
            Floor = current.Floor,
            UsageDescription = current.UsageDescription,
            AreaInSquareFeet = current.AreaInSquareFeet,
            AgreementStartDate = request.AgreementStartDate,
            AgreementEndDate = request.AgreementEndDate,
            BillingStartDate = request.AgreementStartDate,
            LockInPeriodMonths = current.LockInPeriodMonths,
            NoticePeriodMonths = current.NoticePeriodMonths,
            SecurityDepositAmount = current.SecurityDepositAmount,
            AdvancePaymentAmount = 0,
            MonthlyRentAmount = request.MonthlyRentAmount,
            PaymentDueDay = current.PaymentDueDay,
            InterestApplicable = current.InterestApplicable,
            InterestRate = current.InterestRate,
            RentEscalationApplicable = current.RentEscalationApplicable,
            EscalationPercentage = current.EscalationPercentage,
            EscalationFrequencyMonths = current.EscalationFrequencyMonths,
            NextEscalationDate = current.RentEscalationApplicable && current.EscalationFrequencyMonths is { } months
                ? request.AgreementStartDate.AddMonths(months)
                : null,
            IsAutoInvoiceEnabled = current.IsAutoInvoiceEnabled,
            IsUnitExclusive = current.IsUnitExclusive,
            Remarks = HotelMapping.Clean(request.Remarks),
            RenewedFromAgreementId = current.Id,
        };

        await EnsureUniqueNumberAsync(renewal.AgreementNumber, null, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var lastDay = request.AgreementStartDate.AddDays(-1);
        if (current.EffectiveEndDate is null || current.EffectiveEndDate > lastDay)
        {
            current.AgreementEndDate = lastDay;
        }

        db.RentalAgreements.Add(renewal);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var handler in renewalHandlers)
        {
            await handler.OnRenewedAsync(current, renewal, cancellationToken);
        }

        auditService.Add(new AuditEvent(nameof(RentalAgreement), renewal.Id.ToString(), "Renewal",
            Reason: $"Renewed from agreement {current.AgreementNumber}"));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(renewal.Id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var agreement = await FindAsync(id, cancellationToken);
        db.RentalAgreements.Remove(agreement);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<RentalAgreementResponse> SetDocumentAsync(Guid id, Stream content, string fileName, CancellationToken cancellationToken)
    {
        var agreement = await FindAsync(id, cancellationToken);
        var document = await storage.SaveAsync(content, fileName, DocumentCategory.AgreementDocument, nameof(RentalAgreement), id, cancellationToken);
        agreement.AgreementDocumentPath = document.StorageKey;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<DocumentContent> OpenDocumentAsync(Guid id, CancellationToken cancellationToken)
    {
        var agreement = await db.RentalAgreements.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
                        ?? throw new NotFoundException(nameof(RentalAgreement), id);
        if (agreement.AgreementDocumentPath is null)
        {
            throw new NotFoundException("Agreement document", id);
        }

        return storage.Open(agreement.AgreementDocumentPath, $"{agreement.AgreementNumber}{Path.GetExtension(agreement.AgreementDocumentPath)}");
    }

    private async Task EnsureNoOverlapAsync(RentalAgreement agreement, RentalAgreementRequest? request, CancellationToken cancellationToken)
    {
        if (!agreement.IsUnitExclusive || !agreement.IsActive)
        {
            return;
        }

        var unit = agreement.ShopOrUnitNumber.ToLower();
        var candidates = await db.RentalAgreements.AsNoTracking()
            .Where(a => a.Id != agreement.Id && a.HotelId == agreement.HotelId && a.IsActive && a.IsUnitExclusive &&
                        a.ShopOrUnitNumber.ToLower() == unit)
            .ToListAsync(cancellationToken);
        var overlapping = candidates.Where(a => a.Overlaps(agreement.AgreementStartDate, agreement.EffectiveEndDate)).ToList();
        if (overlapping.Count == 0)
        {
            return;
        }

        if (request is not { OverrideOverlap: true })
        {
            throw new ConflictException(
                $"Unit '{agreement.ShopOrUnitNumber}' already has an overlapping active agreement ({string.Join(", ", overlapping.Select(a => a.AgreementNumber))}). " +
                "An administrator can override this with a recorded reason.");
        }

        if (!currentUser.IsInRole(Roles.HotelAdministrator) && !currentUser.IsInRole(Roles.SuperAdministrator))
        {
            throw new ForbiddenOperationException("Only an administrator can override an overlapping agreement.");
        }

        agreement.OverlapOverrideReason = request.OverlapOverrideReason!.Trim();
        auditService.Add(new AuditEvent(nameof(RentalAgreement), agreement.Id.ToString(), "OverlapOverride",
            Reason: agreement.OverlapOverrideReason,
            NewValues: new { OverlappingAgreements = overlapping.Select(a => a.AgreementNumber) }));
    }

    private async Task EnsureReferencesAsync(Guid hotelId, Guid tenantId, CancellationToken cancellationToken)
    {
        if (!await db.Hotels.AnyAsync(h => h.Id == hotelId, cancellationToken))
        {
            throw new NotFoundException(nameof(Hotel), hotelId);
        }

        if (!await db.Tenants.AnyAsync(t => t.Id == tenantId, cancellationToken))
        {
            throw new NotFoundException(nameof(Tenant), tenantId);
        }
    }

    private async Task EnsureUniqueNumberAsync(string number, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (await db.RentalAgreements.AnyAsync(a => a.AgreementNumber == number && a.Id != excludeId, cancellationToken))
        {
            throw new ConflictException($"Agreement number '{number}' is already in use.");
        }
    }

    private async Task<RentalAgreement> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.RentalAgreements.FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
        ?? throw new NotFoundException(nameof(RentalAgreement), id);

    private DateOnly Today() => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

    private static void Apply(RentalAgreement agreement, RentalAgreementRequest request)
    {
        agreement.AgreementNumber = request.AgreementNumber.Trim().ToUpperInvariant();
        agreement.RentalLocationName = request.RentalLocationName.Trim();
        agreement.ShopOrUnitNumber = request.ShopOrUnitNumber.Trim();
        agreement.Floor = HotelMapping.Clean(request.Floor);
        agreement.UsageDescription = HotelMapping.Clean(request.UsageDescription);
        agreement.AreaInSquareFeet = request.AreaInSquareFeet;
        agreement.AgreementStartDate = request.AgreementStartDate;
        agreement.AgreementEndDate = request.AgreementEndDate;
        agreement.BillingStartDate = request.BillingStartDate;
        agreement.LockInPeriodMonths = request.LockInPeriodMonths;
        agreement.NoticePeriodMonths = request.NoticePeriodMonths;
        agreement.SecurityDepositAmount = request.SecurityDepositAmount;
        agreement.AdvancePaymentAmount = request.AdvancePaymentAmount;
        agreement.MonthlyRentAmount = request.MonthlyRentAmount;
        agreement.PaymentDueDay = request.PaymentDueDay;
        agreement.InterestApplicable = request.InterestApplicable;
        agreement.InterestRate = request.InterestApplicable ? request.InterestRate : null;
        agreement.RentEscalationApplicable = request.RentEscalationApplicable;
        agreement.EscalationPercentage = request.RentEscalationApplicable ? request.EscalationPercentage : null;
        agreement.EscalationFrequencyMonths = request.RentEscalationApplicable ? request.EscalationFrequencyMonths : null;
        agreement.NextEscalationDate = request.RentEscalationApplicable ? request.NextEscalationDate : null;
        agreement.IsAutoInvoiceEnabled = request.IsAutoInvoiceEnabled;
        agreement.IsUnitExclusive = request.IsUnitExclusive;
        agreement.Remarks = HotelMapping.Clean(request.Remarks);
    }

    private static readonly System.Linq.Expressions.Expression<Func<RentalAgreement, RentalAgreementResponse>> Projection = a =>
        new RentalAgreementResponse
        {
            Id = a.Id,
            HotelId = a.HotelId,
            HotelName = a.Hotel!.DisplayName,
            HotelStateCode = a.Hotel!.StateCode,
            TenantId = a.TenantId,
            TenantName = a.Tenant!.DisplayName,
            TenantStateCode = a.Tenant!.StateCode,
            TenantIsIgstApplicable = a.Tenant!.IsIgstApplicable,
            AgreementNumber = a.AgreementNumber,
            RentalLocationName = a.RentalLocationName,
            ShopOrUnitNumber = a.ShopOrUnitNumber,
            Floor = a.Floor,
            UsageDescription = a.UsageDescription,
            AreaInSquareFeet = a.AreaInSquareFeet,
            AgreementStartDate = a.AgreementStartDate,
            AgreementEndDate = a.AgreementEndDate,
            BillingStartDate = a.BillingStartDate,
            LockInPeriodMonths = a.LockInPeriodMonths,
            NoticePeriodMonths = a.NoticePeriodMonths,
            SecurityDepositAmount = a.SecurityDepositAmount,
            AdvancePaymentAmount = a.AdvancePaymentAmount,
            MonthlyRentAmount = a.MonthlyRentAmount,
            PaymentDueDay = a.PaymentDueDay,
            InterestApplicable = a.InterestApplicable,
            InterestRate = a.InterestRate,
            RentEscalationApplicable = a.RentEscalationApplicable,
            EscalationPercentage = a.EscalationPercentage,
            EscalationFrequencyMonths = a.EscalationFrequencyMonths,
            NextEscalationDate = a.NextEscalationDate,
            IsAutoInvoiceEnabled = a.IsAutoInvoiceEnabled,
            IsUnitExclusive = a.IsUnitExclusive,
            TerminationDate = a.TerminationDate,
            TerminationReason = a.TerminationReason,
            Remarks = a.Remarks,
            HasDocument = a.AgreementDocumentPath != null,
            OverlapOverrideReason = a.OverlapOverrideReason,
            RenewedFromAgreementId = a.RenewedFromAgreementId,
            IsActive = a.IsActive,
            CreatedAt = a.CreatedAt,
            UpdatedAt = a.UpdatedAt,
            RowVersion = a.RowVersion,
        };

    private static PagedResult<RentalAgreementResponse> WithWarnings(PagedResult<RentalAgreementResponse> page) =>
        page with { Items = page.Items.Select(WithWarning).ToList() };

    internal static RentalAgreementResponse WithWarning(RentalAgreementResponse response) =>
        response with { TaxModeWarning = TaxModeWarning(response.HotelStateCode, response.TenantStateCode, response.TenantIsIgstApplicable) };

    internal static string? TaxModeWarning(string hotelStateCode, string tenantStateCode, bool isIgstApplicable) =>
        (hotelStateCode == tenantStateCode, isIgstApplicable) switch
        {
            (true, true) => "IGST is enabled for this tenant, but the tenant and hotel are in the same state (intra-state supply normally uses CGST + SGST).",
            (false, false) => "IGST is disabled for this tenant, but the tenant and hotel are in different states (inter-state supply normally uses IGST).",
            _ => null,
        };
}

/// <summary>Lets other modules copy related data when an agreement is renewed.</summary>
public interface IAgreementRenewalHandler
{
    Task OnRenewedAsync(RentalAgreement previous, RentalAgreement renewal, CancellationToken cancellationToken);
}
