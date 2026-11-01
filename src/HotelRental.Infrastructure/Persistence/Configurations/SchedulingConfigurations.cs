using HotelRental.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HotelRental.Infrastructure.Persistence.Configurations;

internal sealed class SchedulerConfigurationConfiguration : IEntityTypeConfiguration<SchedulerConfiguration>
{
    public void Configure(EntityTypeBuilder<SchedulerConfiguration> builder)
    {
        builder.ToTable("scheduler_configurations", t =>
        {
            t.HasCheckConstraint("ck_scheduler_configurations_day", "day_of_month IS NULL OR day_of_month BETWEEN 1 AND 31");
            t.HasCheckConstraint("ck_scheduler_configurations_interval", "interval_minutes IS NULL OR interval_minutes BETWEEN 1 AND 1440");
        });
        builder.Property(c => c.JobName).HasMaxLength(60);
        builder.Property(c => c.DisplayName).HasMaxLength(100);
        builder.Property(c => c.Description).HasMaxLength(500);
        builder.Property(c => c.TimeZoneId).HasMaxLength(64);
        builder.Property(c => c.LastStatus).HasMaxLength(30);
        builder.Property(c => c.LastMessage).HasMaxLength(1000);
        builder.Property(c => c.UpdatedBy).HasMaxLength(256);
        builder.HasIndex(c => c.JobName).IsUnique();
    }
}

internal sealed class SchedulerHeartbeatConfiguration : IEntityTypeConfiguration<SchedulerHeartbeat>
{
    public void Configure(EntityTypeBuilder<SchedulerHeartbeat> builder)
    {
        builder.ToTable("scheduler_heartbeats");
        builder.Property(h => h.InstanceName).HasMaxLength(100);
        builder.Property(h => h.MachineName).HasMaxLength(100);
        builder.Property(h => h.Version).HasMaxLength(50);
        builder.HasIndex(h => h.InstanceName).IsUnique();
    }
}
