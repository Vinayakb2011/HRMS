using HotelRental.Domain.Documents;
using HotelRental.Domain.Hotels;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Abstractions;

public partial interface IApplicationDbContext
{
    DbSet<Hotel> Hotels { get; }
    DbSet<HotelBankAccount> HotelBankAccounts { get; }
    DbSet<StoredDocument> Documents { get; }
}
