using HotelRental.Domain.Documents;
using HotelRental.Domain.Hotels;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Infrastructure.Persistence;

public sealed partial class HotelRentalDbContext
{
    public DbSet<Hotel> Hotels => Set<Hotel>();
    public DbSet<HotelBankAccount> HotelBankAccounts => Set<HotelBankAccount>();
    public DbSet<StoredDocument> Documents => Set<StoredDocument>();
}
