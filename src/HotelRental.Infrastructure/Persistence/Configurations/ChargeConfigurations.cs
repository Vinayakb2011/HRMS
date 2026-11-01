using HotelRental.Domain.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelRental.Infrastructure.Persistence.Configurations;

internal sealed class ChargeTypeConfiguration : IEntityTypeConfiguration<ChargeType>
{
    public void Configure(EntityTypeBuilder<ChargeType> builder)
    {
        builder.ToTable("charge_types");
        builder.Property(t => t.Code).HasMaxLength(20);
        builder.Property(t => t.Name).HasMaxLength(100);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.SacCode).HasMaxLength(10);
        builder.Property(t => t.DefaultCgstRate).HasColumnType("numeric(7,4)");
        builder.Property(t => t.DefaultSgstRate).HasColumnType("numeric(7,4)");
        builder.Property(t => t.DefaultIgstRate).HasColumnType("numeric(7,4)");
        builder.HasIndex(t => t.Code).IsUnique().HasFilter("NOT is_deleted");
    }
}

internal sealed class TenantChargeConfigurationConfiguration : IEntityTypeConfiguration<TenantChargeConfiguration>
{
    public void Configure(EntityTypeBuilder<TenantChargeConfiguration> builder)
    {
        builder.ToTable("tenant_charge_configurations", t =>
        {
            t.HasCheckConstraint("ck_tenant_charge_configurations_dates", "effective_to IS NULL OR effective_to >= effective_from");
            t.HasCheckConstraint("ck_tenant_charge_configurations_amounts",
                "(fixed_amount IS NULL OR fixed_amount >= 0) AND (rate_per_square_foot IS NULL OR rate_per_square_foot >= 0) AND (minimum_charge IS NULL OR minimum_charge >= 0)");
            t.HasCheckConstraint("ck_tenant_charge_configurations_tax_rates",
                "cgst_rate BETWEEN 0 AND 100 AND sgst_rate BETWEEN 0 AND 100 AND igst_rate BETWEEN 0 AND 100");
        });
        builder.Ignore(c => c.Rates);
        builder.Property(c => c.RatePerSquareFoot).HasColumnType("numeric(12,4)");
        builder.Property(c => c.AreaInSquareFeet).HasColumnType("numeric(12,2)");
        builder.Property(c => c.CgstRate).HasColumnType("numeric(7,4)");
        builder.Property(c => c.SgstRate).HasColumnType("numeric(7,4)");
        builder.Property(c => c.IgstRate).HasColumnType("numeric(7,4)");
        builder.Property(c => c.LineDescription).HasMaxLength(200);
        builder.HasOne(c => c.RentalAgreement).WithMany().HasForeignKey(c => c.RentalAgreementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.ChargeType).WithMany().HasForeignKey(c => c.ChargeTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.RentalAgreementId, c.ChargeTypeId, c.EffectiveFrom });
    }
}
