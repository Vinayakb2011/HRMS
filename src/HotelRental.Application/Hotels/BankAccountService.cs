using HotelRental.Application.Abstractions;
using HotelRental.Contracts.Hotels;
using HotelRental.Domain.Common;
using HotelRental.Domain.Hotels;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Hotels;

public interface IBankAccountService
{
    Task<IReadOnlyList<BankAccountResponse>> ListAsync(Guid hotelId, CancellationToken cancellationToken);
    Task<BankAccountResponse> GetAsync(Guid hotelId, Guid id, CancellationToken cancellationToken);
    Task<BankAccountResponse> CreateAsync(Guid hotelId, BankAccountRequest request, CancellationToken cancellationToken);
    Task<BankAccountResponse> UpdateAsync(Guid hotelId, Guid id, BankAccountRequest request, CancellationToken cancellationToken);
    Task<BankAccountResponse> SetActiveAsync(Guid hotelId, Guid id, bool isActive, CancellationToken cancellationToken);
    Task<BankAccountResponse> SetDefaultAsync(Guid hotelId, Guid id, CancellationToken cancellationToken);
    Task DeleteAsync(Guid hotelId, Guid id, CancellationToken cancellationToken);
}

internal sealed class BankAccountService(IApplicationDbContext db) : IBankAccountService
{
    public async Task<IReadOnlyList<BankAccountResponse>> ListAsync(Guid hotelId, CancellationToken cancellationToken)
    {
        await EnsureHotelAsync(hotelId, cancellationToken);
        return await db.HotelBankAccounts.AsNoTracking()
            .Where(b => b.HotelId == hotelId)
            .OrderByDescending(b => b.IsDefaultForInvoice).ThenBy(b => b.AccountDisplayName)
            .Select(HotelMapping.ToBankAccountResponse)
            .ToListAsync(cancellationToken);
    }

    public async Task<BankAccountResponse> GetAsync(Guid hotelId, Guid id, CancellationToken cancellationToken) =>
        await db.HotelBankAccounts.AsNoTracking()
            .Where(b => b.HotelId == hotelId && b.Id == id)
            .Select(HotelMapping.ToBankAccountResponse)
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException(nameof(HotelBankAccount), id);

    public async Task<BankAccountResponse> CreateAsync(Guid hotelId, BankAccountRequest request, CancellationToken cancellationToken)
    {
        await EnsureHotelAsync(hotelId, cancellationToken);
        var account = new HotelBankAccount
        {
            HotelId = hotelId,
            AccountDisplayName = string.Empty,
            AccountHolderName = string.Empty,
            BankName = string.Empty,
            AccountNumber = string.Empty,
            IfscCode = string.Empty,
        };
        HotelMapping.Apply(account, request);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (request.IsDefaultForInvoice)
        {
            await ClearDefaultAsync(hotelId, exceptId: account.Id, cancellationToken);
            account.IsDefaultForInvoice = true;
        }

        db.HotelBankAccounts.Add(account);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(hotelId, account.Id, cancellationToken);
    }

    public async Task<BankAccountResponse> UpdateAsync(Guid hotelId, Guid id, BankAccountRequest request, CancellationToken cancellationToken)
    {
        var account = await FindAsync(hotelId, id, cancellationToken);
        db.Entry(account).Property(b => b.RowVersion).OriginalValue = request.RowVersion;
        HotelMapping.Apply(account, request);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (request.IsDefaultForInvoice && !account.IsDefaultForInvoice)
        {
            await ClearDefaultAsync(hotelId, exceptId: id, cancellationToken);
        }

        account.IsDefaultForInvoice = request.IsDefaultForInvoice && account.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(hotelId, id, cancellationToken);
    }

    public async Task<BankAccountResponse> SetActiveAsync(Guid hotelId, Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var account = await FindAsync(hotelId, id, cancellationToken);
        account.IsActive = isActive;
        if (!isActive)
        {
            account.IsDefaultForInvoice = false;
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(hotelId, id, cancellationToken);
    }

    public async Task<BankAccountResponse> SetDefaultAsync(Guid hotelId, Guid id, CancellationToken cancellationToken)
    {
        var account = await FindAsync(hotelId, id, cancellationToken);
        if (!account.IsActive)
        {
            throw new BusinessRuleException("Only an active bank account can be the default for invoices.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await ClearDefaultAsync(hotelId, exceptId: id, cancellationToken);
        account.IsDefaultForInvoice = true;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(hotelId, id, cancellationToken);
    }

    public async Task DeleteAsync(Guid hotelId, Guid id, CancellationToken cancellationToken)
    {
        var account = await FindAsync(hotelId, id, cancellationToken);
        account.IsDefaultForInvoice = false;
        db.HotelBankAccounts.Remove(account);
        await db.SaveChangesAsync(cancellationToken);
    }

    // Saved separately so the unique default index never sees two defaults within one statement batch.
    private async Task ClearDefaultAsync(Guid hotelId, Guid exceptId, CancellationToken cancellationToken)
    {
        var defaults = await db.HotelBankAccounts
            .Where(b => b.HotelId == hotelId && b.IsDefaultForInvoice && b.Id != exceptId)
            .ToListAsync(cancellationToken);
        if (defaults.Count == 0)
        {
            return;
        }

        defaults.ForEach(b => b.IsDefaultForInvoice = false);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<HotelBankAccount> FindAsync(Guid hotelId, Guid id, CancellationToken cancellationToken) =>
        await db.HotelBankAccounts.FirstOrDefaultAsync(b => b.HotelId == hotelId && b.Id == id, cancellationToken)
        ?? throw new NotFoundException(nameof(HotelBankAccount), id);

    private async Task EnsureHotelAsync(Guid hotelId, CancellationToken cancellationToken)
    {
        if (!await db.Hotels.AnyAsync(h => h.Id == hotelId, cancellationToken))
        {
            throw new NotFoundException(nameof(Hotel), hotelId);
        }
    }
}
