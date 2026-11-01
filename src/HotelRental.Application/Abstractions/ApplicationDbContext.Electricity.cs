using HotelRental.Domain.Electricity;
using HotelRental.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Abstractions;

public partial interface IApplicationDbContext
{
    DbSet<ElectricityEntry> ElectricityEntries { get; }
    DbSet<ApplicationSetting> ApplicationSettings { get; }
}
