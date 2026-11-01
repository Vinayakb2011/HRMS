using HotelRental.Domain.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelRental.Infrastructure.Persistence.Configurations;

internal sealed class EmailTemplateConfiguration : IEntityTypeConfiguration<EmailTemplate>
{
    public void Configure(EntityTypeBuilder<EmailTemplate> builder)
    {
        builder.ToTable("email_templates");
        builder.Property(t => t.Code).HasMaxLength(50);
        builder.Property(t => t.Name).HasMaxLength(100);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.SubjectTemplate).HasMaxLength(300);
        builder.Property(t => t.HtmlBodyTemplate).HasMaxLength(20000);
        builder.Property(t => t.TextBodyTemplate).HasMaxLength(10000);
        builder.HasIndex(t => t.Code).IsUnique();
    }
}

internal sealed class EmailOutboxConfiguration : IEntityTypeConfiguration<EmailOutbox>
{
    public void Configure(EntityTypeBuilder<EmailOutbox> builder)
    {
        builder.ToTable("email_outbox", t => t.HasCheckConstraint("ck_email_outbox_attempts", "attempt_count >= 0 AND max_attempts >= 1"));
        builder.Ignore(o => o.CcList);
        builder.Property(o => o.RecipientEmail).HasMaxLength(256);
        builder.Property(o => o.CcAddresses).HasMaxLength(1000);
        builder.Property(o => o.ReplyToEmail).HasMaxLength(256);
        builder.Property(o => o.Subject).HasMaxLength(300);
        builder.Property(o => o.AttachmentPath).HasMaxLength(300);
        builder.Property(o => o.AttachmentFileName).HasMaxLength(200);
        builder.Property(o => o.GmailMessageId).HasMaxLength(300);
        builder.Property(o => o.LastErrorCode).HasMaxLength(50);
        builder.Property(o => o.SanitizedLastError).HasMaxLength(1000);
        builder.Property(o => o.CreatedBy).HasMaxLength(256);
        builder.HasOne<HotelRental.Domain.Invoices.Invoice>().WithMany().HasForeignKey(o => o.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(o => new { o.Status, o.NextAttemptAt });
        builder.HasIndex(o => o.InvoiceId);
        builder.HasIndex(o => o.CreatedAt);
    }
}

internal sealed class EmailAttemptConfiguration : IEntityTypeConfiguration<EmailAttempt>
{
    public void Configure(EntityTypeBuilder<EmailAttempt> builder)
    {
        builder.ToTable("email_attempts");
        builder.Property(a => a.ErrorCode).HasMaxLength(50);
        builder.Property(a => a.SanitizedError).HasMaxLength(1000);
        builder.Property(a => a.ProviderMessageId).HasMaxLength(300);
        builder.Property(a => a.TriggeredBy).HasMaxLength(30);
        builder.HasOne<EmailOutbox>().WithMany().HasForeignKey(a => a.EmailOutboxId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(a => a.EmailOutboxId);
    }
}
