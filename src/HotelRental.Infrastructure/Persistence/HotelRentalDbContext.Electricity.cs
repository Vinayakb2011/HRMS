using HotelRental.Domain.Electricity;
using HotelRental.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Infrastructure.Persistence;

public sealed partial class HotelRentalDbContext
{
    public DbSet<ElectricityEntry> ElectricityEntries => Set<ElectricityEntry>();
    public DbSet<ApplicationSetting> ApplicationSettings => Set<ApplicationSetting>();
}
