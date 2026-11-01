using HotelRental.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Abstractions;

public partial interface IApplicationDbContext
{
    DbSet<SchedulerConfiguration> SchedulerConfigurations { get; }
    DbSet<SchedulerHeartbeat> SchedulerHeartbeats { get; }
}

/// <summary>Sends administrator notifications such as the month-end electricity reminder.</summary>
public interface IAdminNotifier
{
    Task NotifyAsync(IReadOnlyList<string> recipients, string subject, string htmlBody, string textBody, Guid? hotelId,
        CancellationToken cancellationToken);
}
