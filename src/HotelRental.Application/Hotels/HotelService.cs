using HotelRental.Application.Abstractions;
using HotelRental.Application.Common;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Hotels;
using HotelRental.Domain.Common;
using HotelRental.Domain.Documents;
using HotelRental.Domain.Hotels;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Hotels;

public enum HotelImageKind
{
    Logo,
    Signature,
}

public interface IHotelService
{
    Task<PagedResult<HotelResponse>> SearchAsync(HotelQuery query, CancellationToken cancellationToken);
    Task<HotelResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<HotelResponse> CreateAsync(HotelRequest request, CancellationToken cancellationToken);
    Task<HotelResponse> UpdateAsync(Guid id, HotelRequest request, CancellationToken cancellationToken);
    Task<HotelResponse> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
    Task<HotelResponse> SetImageAsync(Guid id, HotelImageKind kind, Stream content, string fileName, CancellationToken cancellationToken);
    Task<DocumentContent> OpenImageAsync(Guid id, HotelImageKind kind, CancellationToken cancellationToken);
}

internal sealed class HotelService(IApplicationDbContext db, IDocumentStorage storage) : IHotelService
{
    public Task<PagedResult<HotelResponse>> SearchAsync(HotelQuery query, CancellationToken cancellationToken)
    {
        var hotels = db.Hotels.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            hotels = hotels.Where(h => h.HotelCode.ToLower().Contains(term) || h.DisplayName.ToLower().Contains(term) ||
                                       h.LegalName.ToLower().Contains(term) || h.City.ToLower().Contains(term) ||
                                       h.GstNumber.ToLower().Contains(term));
        }

        if (query.IsActive is { } isActive)
        {
            hotels = hotels.Where(h => h.IsActive == isActive);
        }

        hotels = query.SortBy?.ToLowerInvariant() switch
        {
            "hotelcode" => hotels.OrderByKey(h => h.HotelCode, query.Descending),
            "city" => hotels.OrderByKey(h => h.City, query.Descending),
            "createdat" => hotels.OrderByKey(h => h.CreatedAt, query.Descending),
            _ => hotels.OrderByKey(h => h.DisplayName, query.Descending),
        };

        return hotels.Select(HotelMapping.ToResponse).ToPagedResultAsync(query, cancellationToken);
    }

    public async Task<HotelResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Hotels.AsNoTracking().Where(h => h.Id == id).Select(HotelMapping.ToResponse).FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException(nameof(Hotel), id);

    public async Task<HotelResponse> CreateAsync(HotelRequest request, CancellationToken cancellationToken)
    {
        var code = request.HotelCode.Trim().ToUpperInvariant();
        await EnsureUniqueCodeAsync(code, null, cancellationToken);
        var hotel = new Hotel
        {
            HotelCode = code,
            LegalName = string.Empty,
            DisplayName = string.Empty,
            AddressLine1 = string.Empty,
            City = string.Empty,
            State = string.Empty,
            StateCode = string.Empty,
            PostalCode = string.Empty,
            PhoneNumber = string.Empty,
            EmailAddress = string.Empty,
            GstNumber = string.Empty,
            PanNumber = string.Empty,
            AuthorizedSignatoryName = string.Empty,
        };
        HotelMapping.Apply(hotel, request);
        db.Hotels.Add(hotel);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(hotel.Id, cancellationToken);
    }

    public async Task<HotelResponse> UpdateAsync(Guid id, HotelRequest request, CancellationToken cancellationToken)
    {
        var hotel = await FindAsync(id, cancellationToken);
        db.Entry(hotel).Property(h => h.RowVersion).OriginalValue = request.RowVersion;
        var code = request.HotelCode.Trim().ToUpperInvariant();
        if (code != hotel.HotelCode)
        {
            await EnsureUniqueCodeAsync(code, id, cancellationToken);
        }

        hotel.HotelCode = code;
        HotelMapping.Apply(hotel, request);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<HotelResponse> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var hotel = await FindAsync(id, cancellationToken);
        hotel.IsActive = isActive;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var hotel = await FindAsync(id, cancellationToken);
        db.Hotels.Remove(hotel);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<HotelResponse> SetImageAsync(
        Guid id, HotelImageKind kind, Stream content, string fileName, CancellationToken cancellationToken)
    {
        var hotel = await FindAsync(id, cancellationToken);
        var category = kind == HotelImageKind.Logo ? DocumentCategory.HotelLogo : DocumentCategory.HotelSignature;
        var document = await storage.SaveAsync(content, fileName, category, nameof(Hotel), id, cancellationToken);
        if (kind == HotelImageKind.Logo)
        {
            hotel.LogoPath = document.StorageKey;
        }
        else
        {
            hotel.SignatureImagePath = document.StorageKey;
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<DocumentContent> OpenImageAsync(Guid id, HotelImageKind kind, CancellationToken cancellationToken)
    {
        var hotel = await db.Hotels.AsNoTracking().FirstOrDefaultAsync(h => h.Id == id, cancellationToken)
                    ?? throw new NotFoundException(nameof(Hotel), id);
        var key = kind == HotelImageKind.Logo ? hotel.LogoPath : hotel.SignatureImagePath;
        if (key is null)
        {
            throw new NotFoundException($"Hotel {kind.ToString().ToLowerInvariant()}", id);
        }

        return storage.Open(key, $"{hotel.HotelCode}-{kind.ToString().ToLowerInvariant()}{Path.GetExtension(key)}");
    }

    private async Task<Hotel> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Hotels.FirstOrDefaultAsync(h => h.Id == id, cancellationToken) ?? throw new NotFoundException(nameof(Hotel), id);

    private async Task EnsureUniqueCodeAsync(string code, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (await db.Hotels.AnyAsync(h => h.HotelCode == code && h.Id != excludeId, cancellationToken))
        {
            throw new ConflictException($"Hotel code '{code}' is already in use.");
        }
    }
}
