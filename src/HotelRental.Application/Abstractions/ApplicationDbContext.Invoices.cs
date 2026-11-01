using HotelRental.Domain.Billing;
using HotelRental.Domain.Invoices;
using HotelRental.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Abstractions;

public partial interface IApplicationDbContext
{
    DbSet<Invoice> Invoices { get; }
    DbSet<InvoiceLine> InvoiceLines { get; }
    DbSet<InvoicePayment> InvoicePayments { get; }
    DbSet<InvoiceSequence> InvoiceSequences { get; }
    DbSet<SchedulerExecution> SchedulerExecutions { get; }
    DbSet<SchedulerExecutionItem> SchedulerExecutionItems { get; }
}

public interface IInvoiceNumberAllocator
{
    /// <summary>Allocates the next number inside the caller's transaction; a rolled-back transaction leaves no gap.</summary>
    Task<string> AllocateAsync(Guid hotelId, InvoiceCategory category, string financialYear, CancellationToken cancellationToken);
}

/// <summary>Runs after an invoice transaction commits (PDF generation, email queueing). Lower order runs first.</summary>
public interface IInvoiceGeneratedHandler
{
    int Order { get; }

    Task OnGeneratedAsync(Guid invoiceId, CancellationToken cancellationToken);
}
