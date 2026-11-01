using HotelRental.Domain.Email;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Infrastructure.Persistence;

public sealed partial class HotelRentalDbContext
{
    public DbSet<EmailTemplate> EmailTemplates => Set<EmailTemplate>();
    public DbSet<EmailOutbox> EmailOutbox => Set<EmailOutbox>();
    public DbSet<EmailAttempt> EmailAttempts => Set<EmailAttempt>();
}
