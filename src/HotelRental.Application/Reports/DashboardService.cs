using HotelRental.Application.Abstractions;
using HotelRental.Application.Common;
using HotelRental.Application.Electricity;
using HotelRental.Application.Scheduling;
using HotelRental.Contracts.Dashboard;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Email;
using HotelRental.Domain.Invoices;
using HotelRental.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Reports;

public interface IDashboardService
{
    Task<DashboardResponse> GetAsync(int? year, int? month, CancellationToken cancellationToken);
}

internal sealed class DashboardService(
    IApplicationDbContext db,
    IElectricityService electricity,
    ISchedulerService scheduler,
    TimeProvider timeProvider) : IDashboardService
{
    private const int TrendMonths = 6;

    public async Task<DashboardResponse> GetAsync(int? year, int? month, CancellationToken cancellationToken)
    {
        var today = HotelClock.Today(ReportPeriods.TimeZone, timeProvider);
        var (billingYear, billingMonth) = ReportPeriods.Month(new() { BillingYear = year, BillingMonth = month }, timeProvider);
        var monthStart = new DateOnly(billingYear, billingMonth, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);

        var receivables = db.Invoices.AsNoTracking().NotVoid().Where(i => i.InvoiceCategory != InvoiceCategory.CreditNote);
        var billed = receivables.Where(i => i.BillingYear == billingYear && i.BillingMonth == billingMonth &&
                                            i.InvoiceCategory != InvoiceCategory.DebitNote);
        var monthTotals = await billed
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                AwaitingEmail = g.Count(i => i.InvoiceStatus == InvoiceStatus.Generated || i.InvoiceStatus == InvoiceStatus.Approved ||
                                             i.InvoiceStatus == InvoiceStatus.QueuedForEmail || i.InvoiceStatus == InvoiceStatus.EmailFailed),
                Sent = g.Count(i => i.SentAt != null),
                Taxable = g.Sum(i => i.TaxableAmount),
                Tax = g.Sum(i => i.CgstAmount + i.SgstAmount + i.IgstAmount),
                Total = g.Sum(i => i.TotalAmount),
            })
            .FirstOrDefaultAsync(cancellationToken);
        var outstanding = await receivables.Where(i => i.BalanceAmount > 0)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Amount = g.Sum(i => i.BalanceAmount),
                OverdueCount = g.Count(i => i.DueDate < today),
                OverdueAmount = g.Sum(i => i.DueDate < today ? i.BalanceAmount : 0),
            })
            .FirstOrDefaultAsync(cancellationToken);
        var collected = await db.InvoicePayments.AsNoTracking()
            .Where(p => p.PaymentDate >= monthStart && p.PaymentDate <= monthEnd)
            .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0;

        var trendStart = monthStart.AddMonths(-(TrendMonths - 1));
        var trendStartKey = trendStart.Year * 12 + trendStart.Month;
        var monthKey = billingYear * 12 + billingMonth;
        var invoicedByMonth = await receivables
            .Where(i => i.BillingYear * 12 + i.BillingMonth >= trendStartKey && i.BillingYear * 12 + i.BillingMonth <= monthKey &&
                        i.InvoiceCategory != InvoiceCategory.DebitNote)
            .GroupBy(i => new { i.BillingYear, i.BillingMonth })
            .Select(g => new { g.Key.BillingYear, g.Key.BillingMonth, Total = g.Sum(i => i.TotalAmount) })
            .ToListAsync(cancellationToken);
        var collectedByMonth = await db.InvoicePayments.AsNoTracking()
            .Where(p => p.PaymentDate >= trendStart && p.PaymentDate <= monthEnd)
            .GroupBy(p => new { p.PaymentDate.Year, p.PaymentDate.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(p => p.Amount) })
            .ToListAsync(cancellationToken);
        var trend = Enumerable.Range(0, TrendMonths).Select(offset =>
        {
            var point = trendStart.AddMonths(offset);
            return new DashboardTrendPoint(point.Year, point.Month,
                invoicedByMonth.Where(i => i.BillingYear == point.Year && i.BillingMonth == point.Month).Sum(i => i.Total),
                collectedByMonth.Where(c => c.Year == point.Year && c.Month == point.Month).Sum(c => c.Total));
        }).ToList();

        var hotelIds = await db.Hotels.AsNoTracking().Where(h => h.IsActive).Select(h => h.Id).ToListAsync(cancellationToken);
        var pendingElectricity = 0;
        foreach (var hotelId in hotelIds)
        {
            var summary = (await electricity.GetWorkspaceAsync(hotelId, billingYear, billingMonth, cancellationToken)).Summary;
            pendingElectricity += summary.Pending + summary.Entered;
        }

        var status = await scheduler.GetStatusAsync(cancellationToken);
        var last = await db.SchedulerExecutions.AsNoTracking()
            .Where(e => e.JobName == JobNames.MonthlyInvoiceGeneration)
            .OrderByDescending(e => e.ActualStartTime)
            .Select(e => new DashboardExecution(e.Id, e.JobName, e.Status.ToString(), e.ActualStartTime, e.BillingYear, e.BillingMonth, e.TotalInvoices))
            .FirstOrDefaultAsync(cancellationToken);

        return new DashboardResponse
        {
            BillingYear = billingYear,
            BillingMonth = billingMonth,
            ActiveHotels = hotelIds.Count,
            ActiveTenants = await db.Tenants.AsNoTracking().CountAsync(t => t.IsActive, cancellationToken),
            ActiveAgreements = await db.RentalAgreements.AsNoTracking()
                .CountAsync(a => a.IsActive && a.TerminationDate == null && (a.AgreementEndDate == null || a.AgreementEndDate >= today), cancellationToken),
            InvoiceCount = monthTotals?.Count ?? 0,
            AwaitingEmailCount = monthTotals?.AwaitingEmail ?? 0,
            SentCount = monthTotals?.Sent ?? 0,
            FailedEmails = await db.EmailOutbox.AsNoTracking()
                .CountAsync(o => o.Status == EmailOutboxStatus.Failed || o.Status == EmailOutboxStatus.DeadLetter, cancellationToken),
            PendingElectricity = pendingElectricity,
            MonthlyTaxableAmount = monthTotals?.Taxable ?? 0,
            MonthlyTaxAmount = monthTotals?.Tax ?? 0,
            MonthlyInvoiceTotal = monthTotals?.Total ?? 0,
            CollectedThisMonth = collected,
            OutstandingAmount = outstanding?.Amount ?? 0,
            OutstandingCount = outstanding?.Count ?? 0,
            OverdueAmount = outstanding?.OverdueAmount ?? 0,
            OverdueCount = outstanding?.OverdueCount ?? 0,
            WorkerOnline = status.WorkerOnline,
            NextScheduledRun = status.NextMonthlyRunAt,
            LastExecution = last,
            Trend = trend,
            Warnings = status.Warnings,
        };
    }
}
