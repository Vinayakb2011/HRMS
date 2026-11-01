using HotelRental.Domain.Documents;
using HotelRental.Domain.Hotels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelRental.Infrastructure.Persistence.Configurations;

internal sealed class HotelConfiguration : IEntityTypeConfiguration<Hotel>
{
    public void Configure(EntityTypeBuilder<Hotel> builder)
    {
        builder.ToTable("hotels");
        builder.Property(h => h.HotelCode).HasMaxLength(20);
        builder.Property(h => h.LegalName).HasMaxLength(200);
        builder.Property(h => h.DisplayName).HasMaxLength(150);
        builder.Property(h => h.AddressLine1).HasMaxLength(200);
        builder.Property(h => h.AddressLine2).HasMaxLength(200);
        builder.Property(h => h.Landmark).HasMaxLength(150);
        builder.Property(h => h.City).HasMaxLength(100);
        builder.Property(h => h.District).HasMaxLength(100);
        builder.Property(h => h.State).HasMaxLength(100);
        builder.Property(h => h.StateCode).HasMaxLength(2).IsFixedLength();
        builder.Property(h => h.Country).HasMaxLength(100);
        builder.Property(h => h.PostalCode).HasMaxLength(10);
        builder.Property(h => h.PhoneNumber).HasMaxLength(25);
        builder.Property(h => h.AlternatePhoneNumber).HasMaxLength(25);
        builder.Property(h => h.EmailAddress).HasMaxLength(256);
        builder.Property(h => h.Website).HasMaxLength(256);
        builder.Property(h => h.GstNumber).HasMaxLength(15).IsFixedLength();
        builder.Property(h => h.PanNumber).HasMaxLength(10).IsFixedLength();
        builder.Property(h => h.CinNumber).HasMaxLength(21);
        builder.Property(h => h.LogoPath).HasMaxLength(300);
        builder.Property(h => h.AuthorizedSignatoryName).HasMaxLength(150);
        builder.Property(h => h.SignatureImagePath).HasMaxLength(300);
        builder.Property(h => h.DefaultCurrency).HasMaxLength(3).IsFixedLength();
        builder.Property(h => h.DefaultTimeZone).HasMaxLength(64);
        builder.Property(h => h.DefaultCgstRate).HasColumnType("numeric(7,4)");
        builder.Property(h => h.DefaultSgstRate).HasColumnType("numeric(7,4)");
        builder.Property(h => h.DefaultIgstRate).HasColumnType("numeric(7,4)");
        builder.Property(h => h.InvoiceTerms).HasMaxLength(4000);
        builder.Property(h => h.PaymentInstructions).HasMaxLength(4000);
        builder.HasIndex(h => h.HotelCode).IsUnique().HasFilter("NOT is_deleted");
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_hotels_financial_year_start_month", "financial_year_start_month BETWEEN 1 AND 12");
            t.HasCheckConstraint("ck_hotels_default_payment_due_day", "default_payment_due_day BETWEEN 1 AND 28");
            t.HasCheckConstraint("ck_hotels_tax_rates",
                "default_cgst_rate BETWEEN 0 AND 100 AND default_sgst_rate BETWEEN 0 AND 100 AND default_igst_rate BETWEEN 0 AND 100");
        });
    }
}

internal sealed class HotelBankAccountConfiguration : IEntityTypeConfiguration<HotelBankAccount>
{
    public void Configure(EntityTypeBuilder<HotelBankAccount> builder)
    {
        builder.ToTable("hotel_bank_accounts", t =>
            t.HasCheckConstraint("ck_hotel_bank_accounts_effective_dates", "effective_to IS NULL OR effective_to >= effective_from"));
        builder.Property(b => b.AccountDisplayName).HasMaxLength(100);
        builder.Property(b => b.AccountHolderName).HasMaxLength(200);
        builder.Property(b => b.BankName).HasMaxLength(150);
        builder.Property(b => b.BranchName).HasMaxLength(150);
        builder.Property(b => b.AccountNumber).HasMaxLength(18);
        builder.Property(b => b.IfscCode).HasMaxLength(11).IsFixedLength();
        builder.Property(b => b.UpiId).HasMaxLength(256);
        builder.Property(b => b.PaymentPayeeName).HasMaxLength(100);
        builder.HasOne(b => b.Hotel).WithMany(h => h.BankAccounts).HasForeignKey(b => b.HotelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(b => b.HotelId, "ux_hotel_bank_accounts_single_default")
            .HasDatabaseName("ux_hotel_bank_accounts_single_default")
            .IsUnique()
            .HasFilter("is_default_for_invoice AND is_active AND NOT is_deleted");
    }
}

internal sealed class StoredDocumentConfiguration : IEntityTypeConfiguration<StoredDocument>
{
    public void Configure(EntityTypeBuilder<StoredDocument> builder)
    {
        builder.ToTable("documents");
        builder.Property(d => d.OriginalFileName).HasMaxLength(200);
        builder.Property(d => d.StorageKey).HasMaxLength(300);
        builder.Property(d => d.ContentType).HasMaxLength(100);
        builder.Property(d => d.Sha256).HasMaxLength(64);
        builder.Property(d => d.RelatedEntityType).HasMaxLength(100);
        builder.HasIndex(d => d.StorageKey).IsUnique();
        builder.HasIndex(d => new { d.RelatedEntityType, d.RelatedEntityId });
    }
}
