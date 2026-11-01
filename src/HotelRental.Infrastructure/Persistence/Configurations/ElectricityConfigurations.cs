using HotelRental.Domain.Electricity;
using HotelRental.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelRental.Infrastructure.Persistence.Configurations;

internal sealed class ElectricityEntryConfiguration : IEntityTypeConfiguration<ElectricityEntry>
{
    public void Configure(EntityTypeBuilder<ElectricityEntry> builder)
    {
        builder.ToTable("electricity_entries", t =>
        {
            t.HasCheckConstraint("ck_electricity_entries_month", "billing_month BETWEEN 1 AND 12");
            t.HasCheckConstraint("ck_electricity_entries_amounts",
                "manual_taxable_amount >= 0 AND (units_consumed IS NULL OR units_consumed >= 0) AND (rate_per_unit IS NULL OR rate_per_unit >= 0)");
            t.HasCheckConstraint("ck_electricity_entries_readings",
                "previous_meter_reading IS NULL OR current_meter_reading IS NULL OR current_meter_reading >= previous_meter_reading");
        });
        builder.Ignore(e => e.IsLocked);
        builder.Property(e => e.PreviousMeterReading).HasColumnType("numeric(14,3)");
        builder.Property(e => e.CurrentMeterReading).HasColumnType("numeric(14,3)");
        builder.Property(e => e.UnitsConsumed).HasColumnType("numeric(14,3)");
        builder.Property(e => e.RatePerUnit).HasColumnType("numeric(12,4)");
        builder.Property(e => e.SourceBillNumber).HasMaxLength(50);
        builder.Property(e => e.SourceDocumentPath).HasMaxLength(300);
        builder.Property(e => e.Remarks).HasMaxLength(1000);
        builder.Property(e => e.SkipReason).HasMaxLength(1000);
        builder.Property(e => e.EnteredBy).HasMaxLength(256);
        builder.Property(e => e.ApprovedBy).HasMaxLength(256);
        builder.HasOne<HotelRental.Domain.Hotels.Hotel>().WithMany().HasForeignKey(e => e.HotelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<HotelRental.Domain.Tenants.Tenant>().WithMany().HasForeignKey(e => e.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<HotelRental.Domain.Tenants.RentalAgreement>().WithMany().HasForeignKey(e => e.RentalAgreementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<HotelRental.Domain.Billing.ChargeType>().WithMany().HasForeignKey(e => e.ChargeTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.RentalAgreementId, e.ChargeTypeId, e.BillingYear, e.BillingMonth }, "ux_electricity_entries_month")
            .HasDatabaseName("ux_electricity_entries_month")
            .IsUnique()
            .HasFilter("entry_status <> 'Cancelled'");
        builder.HasIndex(e => new { e.HotelId, e.BillingYear, e.BillingMonth });
    }
}

internal sealed class ApplicationSettingConfiguration : IEntityTypeConfiguration<ApplicationSetting>
{
    public void Configure(EntityTypeBuilder<ApplicationSetting> builder)
    {
        builder.ToTable("application_settings");
        builder.Property(s => s.Key).HasMaxLength(100);
        builder.Property(s => s.Value).HasMaxLength(2000);
        builder.Property(s => s.Description).HasMaxLength(500);
        builder.HasIndex(s => s.Key).IsUnique();
    }
}
