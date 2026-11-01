using HotelRental.Application.Abstractions;
using HotelRental.Application.Common;
using HotelRental.Application.Hotels;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Tenants;
using HotelRental.Domain.Common;
using HotelRental.Domain.Tenants;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Tenants;

public interface ITenantService
{
    Task<PagedResult<TenantResponse>> SearchAsync(TenantQuery query, CancellationToken cancellationToken);
    Task<TenantResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<TenantResponse> CreateAsync(TenantRequest request, CancellationToken cancellationToken);
    Task<TenantResponse> UpdateAsync(Guid id, TenantRequest request, CancellationToken cancellationToken);
    Task<TenantResponse> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed class TenantService(IApplicationDbContext db, TimeProvider timeProvider) : ITenantService
{
    public Task<PagedResult<TenantResponse>> SearchAsync(TenantQuery query, CancellationToken cancellationToken)
    {
        var tenants = db.Tenants.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            tenants = tenants.Where(t => t.TenantCode.ToLower().Contains(term) || t.DisplayName.ToLower().Contains(term) ||
                                         t.LegalName.ToLower().Contains(term) || t.PrimaryEmail.ToLower().Contains(term) ||
                                         (t.GstNumber != null && t.GstNumber.ToLower().Contains(term)));
        }

        if (query.IsActive is { } isActive)
        {
            tenants = tenants.Where(t => t.IsActive == isActive);
        }

        if (Enum.TryParse<TenantType>(query.TenantType, true, out var type))
        {
            tenants = tenants.Where(t => t.TenantType == type);
        }

        if (query.ExistingTenantBeforeSystem is { } existing)
        {
            tenants = tenants.Where(t => t.ExistingTenantBeforeSystem == existing);
        }

        tenants = query.SortBy?.ToLowerInvariant() switch
        {
            "tenantcode" => tenants.OrderByKey(t => t.TenantCode, query.Descending),
            "city" => tenants.OrderByKey(t => t.City, query.Descending),
            "createdat" => tenants.OrderByKey(t => t.CreatedAt, query.Descending),
            _ => tenants.OrderByKey(t => t.DisplayName, query.Descending),
        };

        return Project(tenants).ToPagedResultAsync(query, cancellationToken);
    }

    public async Task<TenantResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await Project(db.Tenants.AsNoTracking().Where(t => t.Id == id)).FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException(nameof(Tenant), id);

    public async Task<TenantResponse> CreateAsync(TenantRequest request, CancellationToken cancellationToken)
    {
        var code = request.TenantCode.Trim().ToUpperInvariant();
        await EnsureUniqueCodeAsync(code, null, cancellationToken);
        var tenant = new Tenant
        {
            TenantCode = code,
            LegalName = string.Empty,
            DisplayName = string.Empty,
            BillingAddressLine1 = string.Empty,
            City = string.Empty,
            State = string.Empty,
            StateCode = string.Empty,
            PostalCode = string.Empty,
            PrimaryPhone = string.Empty,
            PrimaryEmail = string.Empty,
        };
        Apply(tenant, request);
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(tenant.Id, cancellationToken);
    }

    public async Task<TenantResponse> UpdateAsync(Guid id, TenantRequest request, CancellationToken cancellationToken)
    {
        var tenant = await FindAsync(id, cancellationToken);
        db.Entry(tenant).Property(t => t.RowVersion).OriginalValue = request.RowVersion;
        var code = request.TenantCode.Trim().ToUpperInvariant();
        if (code != tenant.TenantCode)
        {
            await EnsureUniqueCodeAsync(code, id, cancellationToken);
        }

        tenant.TenantCode = code;
        Apply(tenant, request);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<TenantResponse> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var tenant = await FindAsync(id, cancellationToken);
        tenant.IsActive = isActive;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var tenant = await FindAsync(id, cancellationToken);
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var hasCurrentAgreements = await db.RentalAgreements.AnyAsync(a =>
            a.TenantId == id && a.IsActive &&
            (a.TerminationDate == null || a.TerminationDate >= today) &&
            (a.AgreementEndDate == null || a.AgreementEndDate >= today), cancellationToken);
        if (hasCurrentAgreements)
        {
            throw new BusinessRuleException("Terminate or disable the tenant's current rental agreements before deleting the tenant.");
        }

        db.Tenants.Remove(tenant);
        await db.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<TenantResponse> Project(IQueryable<Tenant> tenants)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        return tenants.Select(t => new TenantResponse
        {
            Id = t.Id,
            TenantCode = t.TenantCode,
            TenantType = t.TenantType.ToString(),
            LegalName = t.LegalName,
            DisplayName = t.DisplayName,
            ContactPersonName = t.ContactPersonName,
            BillingAddressLine1 = t.BillingAddressLine1,
            BillingAddressLine2 = t.BillingAddressLine2,
            City = t.City,
            State = t.State,
            StateCode = t.StateCode,
            Country = t.Country,
            PostalCode = t.PostalCode,
            PrimaryPhone = t.PrimaryPhone,
            AlternatePhone = t.AlternatePhone,
            PrimaryEmail = t.PrimaryEmail,
            CcEmailAddresses = t.CcEmailAddresses,
            GstNumber = t.GstNumber,
            PanNumber = t.PanNumber,
            TaxRegistrationStatus = t.TaxRegistrationStatus.ToString(),
            IsIgstApplicable = t.IsIgstApplicable,
            TdsApplicable = t.TdsApplicable,
            DefaultTdsRate = t.DefaultTdsRate,
            ExistingTenantBeforeSystem = t.ExistingTenantBeforeSystem,
            OriginalRentalStartDate = t.OriginalRentalStartDate,
            MigrationRemarks = t.MigrationRemarks,
            IsActive = t.IsActive,
            ActiveAgreementCount = db.RentalAgreements.Count(a => a.TenantId == t.Id && a.IsActive &&
                                                                  (a.TerminationDate == null || a.TerminationDate >= today)),
            CreatedAt = t.CreatedAt,
            CreatedBy = t.CreatedBy,
            UpdatedAt = t.UpdatedAt,
            UpdatedBy = t.UpdatedBy,
            RowVersion = t.RowVersion,
        });
    }

    private static void Apply(Tenant tenant, TenantRequest request)
    {
        tenant.TenantType = Enum.Parse<TenantType>(request.TenantType, true);
        tenant.LegalName = request.LegalName.Trim();
        tenant.DisplayName = request.DisplayName.Trim();
        tenant.ContactPersonName = HotelMapping.Clean(request.ContactPersonName);
        tenant.BillingAddressLine1 = request.BillingAddressLine1.Trim();
        tenant.BillingAddressLine2 = HotelMapping.Clean(request.BillingAddressLine2);
        tenant.City = request.City.Trim();
        tenant.State = request.State.Trim();
        tenant.StateCode = request.StateCode.Trim();
        tenant.Country = request.Country.Trim();
        tenant.PostalCode = request.PostalCode.Trim();
        tenant.PrimaryPhone = request.PrimaryPhone.Trim();
        tenant.AlternatePhone = HotelMapping.Clean(request.AlternatePhone);
        tenant.PrimaryEmail = request.PrimaryEmail.Trim();
        tenant.CcEmailAddresses = string.IsNullOrWhiteSpace(request.CcEmailAddresses)
            ? null
            : string.Join("; ", request.CcEmailAddresses.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        tenant.GstNumber = HotelMapping.Clean(request.GstNumber)?.ToUpperInvariant();
        tenant.PanNumber = HotelMapping.Clean(request.PanNumber)?.ToUpperInvariant();
        tenant.TaxRegistrationStatus = Enum.Parse<TaxRegistrationStatus>(request.TaxRegistrationStatus, true);
        tenant.IsIgstApplicable = request.IsIgstApplicable;
        tenant.TdsApplicable = request.TdsApplicable;
        tenant.DefaultTdsRate = request.TdsApplicable ? request.DefaultTdsRate : null;
        tenant.ExistingTenantBeforeSystem = request.ExistingTenantBeforeSystem;
        tenant.OriginalRentalStartDate = request.OriginalRentalStartDate;
        tenant.MigrationRemarks = HotelMapping.Clean(request.MigrationRemarks);
    }

    private async Task<Tenant> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Tenants.FirstOrDefaultAsync(t => t.Id == id, cancellationToken) ?? throw new NotFoundException(nameof(Tenant), id);

    private async Task EnsureUniqueCodeAsync(string code, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (await db.Tenants.AnyAsync(t => t.TenantCode == code && t.Id != excludeId, cancellationToken))
        {
            throw new ConflictException($"Tenant code '{code}' is already in use.");
        }
    }
}
