using HotelRental.Domain.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelRental.Infrastructure.Persistence.Configurations;

internal sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("tenants", t =>
            t.HasCheckConstraint("ck_tenants_tds_rate", "default_tds_rate IS NULL OR default_tds_rate BETWEEN 0 AND 100"));
        builder.Ignore(t => t.CcEmailList);
        builder.Property(t => t.TenantCode).HasMaxLength(20);
        builder.Property(t => t.LegalName).HasMaxLength(200);
        builder.Property(t => t.DisplayName).HasMaxLength(150);
        builder.Property(t => t.ContactPersonName).HasMaxLength(150);
        builder.Property(t => t.BillingAddressLine1).HasMaxLength(200);
        builder.Property(t => t.BillingAddressLine2).HasMaxLength(200);
        builder.Property(t => t.City).HasMaxLength(100);
        builder.Property(t => t.State).HasMaxLength(100);
        builder.Property(t => t.StateCode).HasMaxLength(2).IsFixedLength();
        builder.Property(t => t.Country).HasMaxLength(100);
        builder.Property(t => t.PostalCode).HasMaxLength(10);
        builder.Property(t => t.PrimaryPhone).HasMaxLength(25);
        builder.Property(t => t.AlternatePhone).HasMaxLength(25);
        builder.Property(t => t.PrimaryEmail).HasMaxLength(256);
        builder.Property(t => t.CcEmailAddresses).HasMaxLength(1000);
        builder.Property(t => t.GstNumber).HasMaxLength(15).IsFixedLength();
        builder.Property(t => t.PanNumber).HasMaxLength(10).IsFixedLength();
        builder.Property(t => t.DefaultTdsRate).HasColumnType("numeric(7,4)");
        builder.Property(t => t.MigrationRemarks).HasMaxLength(2000);
        builder.HasIndex(t => t.TenantCode).IsUnique().HasFilter("NOT is_deleted");
        builder.HasIndex(t => t.DisplayName);
    }
}

internal sealed class RentalAgreementConfiguration : IEntityTypeConfiguration<RentalAgreement>
{
    public void Configure(EntityTypeBuilder<RentalAgreement> builder)
    {
        builder.ToTable("rental_agreements", t =>
        {
            t.HasCheckConstraint("ck_rental_agreements_dates",
                "(agreement_end_date IS NULL OR agreement_end_date >= agreement_start_date) AND billing_start_date >= agreement_start_date");
            t.HasCheckConstraint("ck_rental_agreements_amounts",
                "monthly_rent_amount >= 0 AND security_deposit_amount >= 0 AND advance_payment_amount >= 0 AND area_in_square_feet >= 0");
            t.HasCheckConstraint("ck_rental_agreements_payment_due_day", "payment_due_day IS NULL OR payment_due_day BETWEEN 1 AND 28");
        });
        builder.Ignore(a => a.EffectiveEndDate);
        builder.Property(a => a.AgreementNumber).HasMaxLength(50);
        builder.Property(a => a.RentalLocationName).HasMaxLength(150);
        builder.Property(a => a.ShopOrUnitNumber).HasMaxLength(50);
        builder.Property(a => a.Floor).HasMaxLength(30);
        builder.Property(a => a.UsageDescription).HasMaxLength(500);
        builder.Property(a => a.AreaInSquareFeet).HasColumnType("numeric(12,2)");
        builder.Property(a => a.InterestRate).HasColumnType("numeric(7,4)");
        builder.Property(a => a.EscalationPercentage).HasColumnType("numeric(7,4)");
        builder.Property(a => a.TerminationReason).HasMaxLength(1000);
        builder.Property(a => a.Remarks).HasMaxLength(2000);
        builder.Property(a => a.AgreementDocumentPath).HasMaxLength(300);
        builder.Property(a => a.OverlapOverrideReason).HasMaxLength(1000);
        builder.HasOne(a => a.Hotel).WithMany().HasForeignKey(a => a.HotelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Tenant).WithMany().HasForeignKey(a => a.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RentalAgreement>().WithMany().HasForeignKey(a => a.RenewedFromAgreementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.AgreementNumber).IsUnique().HasFilter("NOT is_deleted");
        builder.HasIndex(a => new { a.HotelId, a.ShopOrUnitNumber });
    }
}

internal sealed class OpeningBalanceConfiguration : IEntityTypeConfiguration<OpeningBalance>
{
    public void Configure(EntityTypeBuilder<OpeningBalance> builder)
    {
        builder.ToTable("opening_balances");
        builder.Property(b => b.Reference).HasMaxLength(100);
        builder.Property(b => b.Remarks).HasMaxLength(1000);
        builder.HasOne<HotelRental.Domain.Hotels.Hotel>().WithMany().HasForeignKey(b => b.HotelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(b => b.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RentalAgreement>().WithMany().HasForeignKey(b => b.RentalAgreementId).OnDelete(DeleteBehavior.Restrict);
    }
}
