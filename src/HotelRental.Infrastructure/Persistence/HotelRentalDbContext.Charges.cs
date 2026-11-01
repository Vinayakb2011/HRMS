using HotelRental.Domain.Billing;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Infrastructure.Persistence;

public sealed partial class HotelRentalDbContext
{
    public DbSet<ChargeType> ChargeTypes => Set<ChargeType>();
    public DbSet<TenantChargeConfiguration> TenantChargeConfigurations => Set<TenantChargeConfiguration>();
}
