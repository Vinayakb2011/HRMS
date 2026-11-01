using HotelRental.Domain.Invoices;
using HotelRental.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Infrastructure.Persistence;

public sealed partial class HotelRentalDbContext
{
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<InvoicePayment> InvoicePayments => Set<InvoicePayment>();
    public DbSet<InvoiceSequence> InvoiceSequences => Set<InvoiceSequence>();
    public DbSet<SchedulerExecution> SchedulerExecutions => Set<SchedulerExecution>();
    public DbSet<SchedulerExecutionItem> SchedulerExecutionItems => Set<SchedulerExecutionItem>();
}
