using HotelRental.Domain.Tenants;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Abstractions;

public partial interface IApplicationDbContext
{
    DbSet<Tenant> Tenants { get; }
    DbSet<RentalAgreement> RentalAgreements { get; }
    DbSet<OpeningBalance> OpeningBalances { get; }
}
