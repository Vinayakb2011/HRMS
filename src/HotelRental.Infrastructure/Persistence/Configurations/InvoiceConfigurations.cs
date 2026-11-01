using HotelRental.Domain.Invoices;
using HotelRental.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelRental.Infrastructure.Persistence.Configurations;

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("invoices", t =>
        {
            t.HasCheckConstraint("ck_invoices_month", "billing_month BETWEEN 1 AND 12");
            t.HasCheckConstraint("ck_invoices_amounts",
                "taxable_amount >= 0 AND cgst_amount >= 0 AND sgst_amount >= 0 AND igst_amount >= 0 AND total_amount >= 0 AND amount_paid >= 0 AND credits_applied >= 0 AND balance_amount >= 0");
            t.HasCheckConstraint("ck_invoices_tax_exclusive", "igst_amount = 0 OR (cgst_amount = 0 AND sgst_amount = 0)");
            t.HasCheckConstraint("ck_invoices_period", "billing_period_end >= billing_period_start");
        });
        builder.Ignore(i => i.IsNote);
        builder.Ignore(i => i.IsVoid);
        builder.Ignore(i => i.Snapshot);
        builder.Property(i => i.InvoiceNumber).HasMaxLength(50);
        builder.Property(i => i.BillingUnitKey).HasMaxLength(40);
        builder.Property(i => i.FinancialYear).HasMaxLength(10);
        builder.Property(i => i.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(i => i.PlaceOfSupply).HasMaxLength(120);
        builder.Property(i => i.TenantGstNumberSnapshot).HasMaxLength(15);
        builder.Property(i => i.TenantPanNumberSnapshot).HasMaxLength(10);
        builder.Property(i => i.HotelGstNumberSnapshot).HasMaxLength(15);
        builder.Property(i => i.HotelPanNumberSnapshot).HasMaxLength(10);
        builder.Property(i => i.AmountInWords).HasMaxLength(300);
        builder.Property(i => i.PdfFilePath).HasMaxLength(300);
        builder.Property(i => i.PdfChecksum).HasMaxLength(64);
        builder.Property(i => i.ApprovedBy).HasMaxLength(256);
        builder.Property(i => i.CancelledBy).HasMaxLength(256);
        builder.Property(i => i.CancellationReason).HasMaxLength(1000);
        builder.Property(i => i.SnapshotJson).HasColumnType("jsonb");
        builder.HasMany(i => i.Lines).WithOne().HasForeignKey(l => l.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<HotelRental.Domain.Hotels.Hotel>().WithMany().HasForeignKey(i => i.HotelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<HotelRental.Domain.Tenants.Tenant>().WithMany().HasForeignKey(i => i.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<HotelRental.Domain.Tenants.RentalAgreement>().WithMany().HasForeignKey(i => i.RentalAgreementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<HotelRental.Domain.Billing.ChargeType>().WithMany().HasForeignKey(i => i.ChargeTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Invoice>().WithMany().HasForeignKey(i => i.OriginalInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SchedulerExecution>().WithMany().HasForeignKey(i => i.SchedulerExecutionId).OnDelete(DeleteBehavior.Restrict);

        // Retries and reruns cannot create a second live invoice for the same agreement, charge and month.
        builder.HasIndex(i => new { i.RentalAgreementId, i.BillingUnitKey, i.BillingYear, i.BillingMonth }, "ux_invoices_billing_unit_month")
            .HasDatabaseName("ux_invoices_billing_unit_month")
            .IsUnique()
            .HasFilter("invoice_status NOT IN ('Cancelled', 'Replaced') AND invoice_category NOT IN ('CreditNote', 'DebitNote')");
        builder.HasIndex(i => new { i.HotelId, i.InvoiceNumber }).IsUnique();
        builder.HasIndex(i => new { i.BillingYear, i.BillingMonth, i.HotelId });
        builder.HasIndex(i => new { i.TenantId, i.InvoiceDate });
        builder.HasIndex(i => i.InvoiceStatus);
    }
}

internal sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.ToTable("invoice_lines", t => t.HasCheckConstraint("ck_invoice_lines_tax_exclusive", "igst_amount = 0 OR (cgst_amount = 0 AND sgst_amount = 0)"));
        builder.Property(l => l.Description).HasMaxLength(300);
        builder.Property(l => l.SacCode).HasMaxLength(10);
        builder.Property(l => l.Quantity).HasColumnType("numeric(14,3)");
        builder.Property(l => l.Unit).HasMaxLength(20);
        builder.Property(l => l.Rate).HasColumnType("numeric(18,4)");
        builder.Property(l => l.CgstRate).HasColumnType("numeric(7,4)");
        builder.Property(l => l.SgstRate).HasColumnType("numeric(7,4)");
        builder.Property(l => l.IgstRate).HasColumnType("numeric(7,4)");
        builder.HasOne<HotelRental.Domain.Billing.ChargeType>().WithMany().HasForeignKey(l => l.ChargeTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class InvoicePaymentConfiguration : IEntityTypeConfiguration<InvoicePayment>
{
    public void Configure(EntityTypeBuilder<InvoicePayment> builder)
    {
        builder.ToTable("invoice_payments", t => t.HasCheckConstraint("ck_invoice_payments_amount", "amount > 0"));
        builder.Property(p => p.Reference).HasMaxLength(100);
        builder.Property(p => p.Remarks).HasMaxLength(500);
        builder.HasOne<Invoice>().WithMany().HasForeignKey(p => p.InvoiceId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class InvoiceSequenceConfiguration : IEntityTypeConfiguration<InvoiceSequence>
{
    public void Configure(EntityTypeBuilder<InvoiceSequence> builder)
    {
        builder.ToTable("invoice_sequences", t =>
        {
            t.HasCheckConstraint("ck_invoice_sequences_next_number", "next_number >= 1");
            t.HasCheckConstraint("ck_invoice_sequences_padding", "padding_length BETWEEN 1 AND 12");
        });
        builder.Property(s => s.Prefix).HasMaxLength(20);
        builder.Property(s => s.FinancialYear).HasMaxLength(10);
        builder.Property(s => s.Separator).HasMaxLength(3);
        builder.HasOne<HotelRental.Domain.Hotels.Hotel>().WithMany().HasForeignKey(s => s.HotelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => new { s.HotelId, s.InvoiceCategory, s.FinancialYear }).IsUnique();
    }
}

internal sealed class SchedulerExecutionConfiguration : IEntityTypeConfiguration<SchedulerExecution>
{
    public void Configure(EntityTypeBuilder<SchedulerExecution> builder)
    {
        builder.ToTable("scheduler_executions");
        builder.Property(e => e.JobName).HasMaxLength(60);
        builder.Property(e => e.ErrorSummary).HasMaxLength(8000);
        builder.Property(e => e.TriggeredByUserName).HasMaxLength(256);
        builder.Property(e => e.LockKey).HasMaxLength(100);
        builder.HasMany(e => e.Items).WithOne().HasForeignKey(i => i.SchedulerExecutionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(e => e.LockKey).IsUnique().HasFilter("lock_key IS NOT NULL");
        builder.HasIndex(e => new { e.JobName, e.ActualStartTime });
        builder.HasIndex(e => new { e.BillingYear, e.BillingMonth });
    }
}

internal sealed class SchedulerExecutionItemConfiguration : IEntityTypeConfiguration<SchedulerExecutionItem>
{
    public void Configure(EntityTypeBuilder<SchedulerExecutionItem> builder)
    {
        builder.ToTable("scheduler_execution_items");
        builder.Property(i => i.TenantName).HasMaxLength(150);
        builder.Property(i => i.AgreementNumber).HasMaxLength(50);
        builder.Property(i => i.ChargeDescription).HasMaxLength(150);
        builder.Property(i => i.InvoiceNumber).HasMaxLength(50);
        builder.Property(i => i.Message).HasMaxLength(2000);
        builder.HasIndex(i => new { i.SchedulerExecutionId, i.Status });
    }
}
