using HotelRental.Domain.Billing;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Abstractions;

public partial interface IApplicationDbContext
{
    DbSet<ChargeType> ChargeTypes { get; }
    DbSet<TenantChargeConfiguration> TenantChargeConfigurations { get; }
}
