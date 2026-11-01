using HotelRental.Application.Abstractions;
using HotelRental.Application.Hotels;
using HotelRental.Contracts.Tenants;
using HotelRental.Domain.Common;
using HotelRental.Domain.Hotels;
using HotelRental.Domain.Tenants;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Tenants;

public interface IOpeningBalanceService
{
    Task<IReadOnlyList<OpeningBalanceResponse>> ListAsync(Guid? hotelId, Guid? tenantId, CancellationToken cancellationToken);
    Task<OpeningBalanceResponse> CreateAsync(OpeningBalanceRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed class OpeningBalanceService(IApplicationDbContext db) : IOpeningBalanceService
{
    public async Task<IReadOnlyList<OpeningBalanceResponse>> ListAsync(Guid? hotelId, Guid? tenantId, CancellationToken cancellationToken)
    {
        var balances = db.OpeningBalances.AsNoTracking();
        if (hotelId is { } hotel)
        {
            balances = balances.Where(b => b.HotelId == hotel);
        }

        if (tenantId is { } tenant)
        {
            balances = balances.Where(b => b.TenantId == tenant);
        }

        return await (from balance in balances
                      join t in db.Tenants on balance.TenantId equals t.Id
                      orderby balance.AsOfDate descending
                      select new OpeningBalanceResponse
                      {
                          Id = balance.Id,
                          HotelId = balance.HotelId,
                          TenantId = balance.TenantId,
                          TenantName = t.DisplayName,
                          RentalAgreementId = balance.RentalAgreementId,
                          AsOfDate = balance.AsOfDate,
                          Amount = balance.Amount,
                          Reference = balance.Reference,
                          Remarks = balance.Remarks,
                          CreatedAt = balance.CreatedAt,
                          CreatedBy = balance.CreatedBy,
                      }).ToListAsync(cancellationToken);
    }

    public async Task<OpeningBalanceResponse> CreateAsync(OpeningBalanceRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Hotels.AnyAsync(h => h.Id == request.HotelId, cancellationToken))
        {
            throw new NotFoundException(nameof(Hotel), request.HotelId);
        }

        if (!await db.Tenants.AnyAsync(t => t.Id == request.TenantId, cancellationToken))
        {
            throw new NotFoundException(nameof(Tenant), request.TenantId);
        }

        if (request.RentalAgreementId is { } agreementId &&
            !await db.RentalAgreements.AnyAsync(a => a.Id == agreementId && a.TenantId == request.TenantId && a.HotelId == request.HotelId, cancellationToken))
        {
            throw new BusinessRuleException("The agreement does not belong to the selected hotel and tenant.");
        }

        var balance = new OpeningBalance
        {
            HotelId = request.HotelId,
            TenantId = request.TenantId,
            RentalAgreementId = request.RentalAgreementId,
            AsOfDate = request.AsOfDate,
            Amount = request.Amount,
            Reference = HotelMapping.Clean(request.Reference),
            Remarks = HotelMapping.Clean(request.Remarks),
        };
        db.OpeningBalances.Add(balance);
        await db.SaveChangesAsync(cancellationToken);
        return (await ListAsync(request.HotelId, request.TenantId, cancellationToken)).Single(b => b.Id == balance.Id);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var balance = await db.OpeningBalances.FirstOrDefaultAsync(b => b.Id == id, cancellationToken)
                      ?? throw new NotFoundException(nameof(OpeningBalance), id);
        db.OpeningBalances.Remove(balance);
        await db.SaveChangesAsync(cancellationToken);
    }
}
