using HotelRental.Application.Abstractions;
using HotelRental.Contracts.Reports;
using HotelRental.Domain.Common;
using HotelRental.Domain.Invoices;
using Microsoft.EntityFrameworkCore;
using static HotelRental.Contracts.Reports.ReportColumnTypes;
using IndianCurrency = HotelRental.Domain.Billing.IndianCurrency;
using InvoiceCategory = HotelRental.Domain.Billing.InvoiceCategory;

namespace HotelRental.Application.Reports;

internal sealed class OutstandingAgeingReport(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider) : IReport
{
    public string Code => "outstanding-ageing";
    public string Title => "Outstanding & ageing";
    public string Description => "Unpaid invoices on a date, bucketed by days past the due date.";
    public string Category => ReportCategories.Receivables;
    public IReadOnlyList<string> Filters => [ReportFilters.AsOf, ReportFilters.Hotel, ReportFilters.Tenant];

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var asOf = ReportPeriods.AsOf(query, timeProvider);
        var invoices = await ReportPeriods.TakeCappedAsync(
            InvoiceReportQueries.Scoped(db, query).NotVoid()
                .Where(i => i.InvoiceCategory != InvoiceCategory.CreditNote && i.InvoiceDate <= asOf && i.TotalAmount > 0)
                .OrderBy(i => i.DueDate).ThenBy(i => i.InvoiceNumber)
                .Select(i => new { i.Id, i.InvoiceNumber, i.InvoiceDate, i.DueDate, i.TenantId, i.TotalAmount }),
            cancellationToken);
        var ids = invoices.Select(i => i.Id).ToList();

        // Balances are rebuilt as of the date so later payments and credit notes do not hide historical arrears.
        var paid = await db.InvoicePayments.AsNoTracking()
            .Where(p => ids.Contains(p.InvoiceId) && p.PaymentDate <= asOf)
            .GroupBy(p => p.InvoiceId)
            .Select(g => new { InvoiceId = g.Key, Amount = g.Sum(p => p.Amount) })
            .ToDictionaryAsync(p => p.InvoiceId, p => p.Amount, cancellationToken);
        var credited = await db.Invoices.AsNoTracking().NotVoid()
            .Where(n => n.InvoiceCategory == InvoiceCategory.CreditNote && n.OriginalInvoiceId != null && ids.Contains(n.OriginalInvoiceId!.Value) &&
                        n.InvoiceDate <= asOf)
            .GroupBy(n => n.OriginalInvoiceId!.Value)
            .Select(g => new { InvoiceId = g.Key, Amount = g.Sum(n => n.TotalAmount) })
            .ToDictionaryAsync(n => n.InvoiceId, n => n.Amount, cancellationToken);
        var tenants = await lookups.TenantsAsync(cancellationToken);

        var rows = new List<Dictionary<string, object?>>();
        foreach (var invoice in invoices.Take(ReportPeriods.MaxRows))
        {
            var balance = Math.Max(0, invoice.TotalAmount - paid.GetValueOrDefault(invoice.Id) - credited.GetValueOrDefault(invoice.Id));
            if (balance == 0)
            {
                continue;
            }

            var daysOverdue = Math.Max(0, asOf.DayNumber - invoice.DueDate.DayNumber);
            rows.Add(new Dictionary<string, object?>
            {
                ["tenant"] = tenants.GetValueOrDefault(invoice.TenantId).Name,
                ["invoiceNumber"] = invoice.InvoiceNumber,
                ["invoiceDate"] = invoice.InvoiceDate,
                ["dueDate"] = invoice.DueDate,
                ["daysOverdue"] = daysOverdue,
                ["notDue"] = asOf <= invoice.DueDate ? balance : 0m,
                ["days0to30"] = asOf > invoice.DueDate && daysOverdue <= 30 ? balance : 0m,
                ["days31to60"] = daysOverdue is > 30 and <= 60 ? balance : 0m,
                ["days61to90"] = daysOverdue is > 60 and <= 90 ? balance : 0m,
                ["days90plus"] = daysOverdue > 90 ? balance : 0m,
                ["balance"] = balance,
            });
        }

        rows = rows.OrderBy(r => r["tenant"] as string).ThenBy(r => (DateOnly)r["dueDate"]!).ToList();
        return new ReportData(
            await lookups.ScopeAsync(query, $"As of {asOf:dd-MMM-yyyy}", cancellationToken) + " · invoices only; opening balances are on the tenant statement",
            [
                new("tenant", "Tenant"),
                new("invoiceNumber", "Invoice"),
                new("invoiceDate", "Date", Date, InPdf: false),
                new("dueDate", "Due", Date),
                new("daysOverdue", "Days overdue", Number),
                new("notDue", "Not due", Money, true),
                new("days0to30", "1-30 days", Money, true),
                new("days31to60", "31-60 days", Money, true),
                new("days61to90", "61-90 days", Money, true),
                new("days90plus", "Over 90 days", Money, true),
                new("balance", "Balance", Money, true),
            ],
            rows,
            invoices.Count > ReportPeriods.MaxRows);
    }
}

internal sealed class CollectionsReport(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider) : IReport
{
    public string Code => "collections";
    public string Title => "Collections";
    public string Description => "Payments recorded against invoices, by payment date and mode.";
    public string Category => ReportCategories.Receivables;
    public IReadOnlyList<string> Filters => [ReportFilters.DateRange, ReportFilters.Hotel, ReportFilters.Tenant, ReportFilters.Status];
    public IReadOnlyList<string> StatusOptions => Enum.GetNames<PaymentMode>();

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var (from, to) = ReportPeriods.Range(query, timeProvider);
        var mode = ReportPeriods.ParseStatus<PaymentMode>(query.Status);
        var source = db.InvoicePayments.AsNoTracking().Where(p => p.PaymentDate >= from && p.PaymentDate <= to);
        if (mode is { } wanted)
        {
            source = source.Where(p => p.PaymentMode == wanted);
        }

        var payments = from payment in source
                       join invoice in InvoiceReportQueries.Scoped(db, query) on payment.InvoiceId equals invoice.Id
                       orderby payment.PaymentDate, invoice.InvoiceNumber
                       select new
                       {
                           payment.PaymentDate,
                           invoice.InvoiceNumber,
                           invoice.TenantId,
                           invoice.HotelId,
                           payment.PaymentMode,
                           payment.Reference,
                           payment.Amount,
                           payment.CreatedBy,
                       };
        var list = await ReportPeriods.TakeCappedAsync(payments, cancellationToken);
        var tenants = await lookups.TenantsAsync(cancellationToken);
        var hotels = await lookups.HotelsAsync(cancellationToken);

        var rows = list.Take(ReportPeriods.MaxRows).Select(p => new Dictionary<string, object?>
        {
            ["paymentDate"] = p.PaymentDate,
            ["invoiceNumber"] = p.InvoiceNumber,
            ["tenant"] = tenants.GetValueOrDefault(p.TenantId).Name,
            ["hotel"] = hotels.GetValueOrDefault(p.HotelId),
            ["mode"] = p.PaymentMode.ToString(),
            ["reference"] = p.Reference,
            ["amount"] = p.Amount,
            ["recordedBy"] = p.CreatedBy,
        }).ToList();

        return new ReportData(
            await lookups.ScopeAsync(query, ReportPeriods.Describe(from, to), cancellationToken),
            [
                new("paymentDate", "Date", Date),
                new("invoiceNumber", "Invoice"),
                new("tenant", "Tenant"),
                new("hotel", "Hotel", InPdf: false),
                new("mode", "Mode", Status),
                new("reference", "Reference"),
                new("amount", "Amount", Money, true),
                new("recordedBy", "Recorded by", InPdf: false),
            ],
            rows,
            list.Count > ReportPeriods.MaxRows);
    }
}

internal sealed class TenantStatementReport(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider) : IReport
{
    public string Code => "tenant-statement";
    public string Title => "Tenant statement of account";
    public string Description => "Opening balance, invoices, notes and payments with a running balance for one tenant.";
    public string Category => ReportCategories.Receivables;
    public IReadOnlyList<string> Filters => [ReportFilters.TenantRequired, ReportFilters.DateRange, ReportFilters.Hotel];

    private sealed record Entry(DateOnly Date, int Order, string Type, string Reference, string Description, decimal Debit, decimal Credit);

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        if (query.TenantId is not { } tenantId)
        {
            throw new BusinessRuleException("Choose a tenant for the statement.");
        }

        var (from, to) = ReportPeriods.Range(query, timeProvider);
        var openings = db.OpeningBalances.AsNoTracking().Where(o => o.TenantId == tenantId && o.IsActive);
        if (query.HotelId is { } hotelId)
        {
            openings = openings.Where(o => o.HotelId == hotelId);
        }

        var documents = InvoiceReportQueries.Scoped(db, query).NotVoid().Where(i => i.InvoiceDate <= to);
        var entries = new List<Entry>();
        entries.AddRange((await openings.Where(o => o.AsOfDate <= to).ToListAsync(cancellationToken)).Select(o => new Entry(
            o.AsOfDate, 0, "Opening balance", o.Reference ?? string.Empty, o.Remarks ?? "Balance before this system",
            o.Amount > 0 ? o.Amount : 0, o.Amount < 0 ? -o.Amount : 0)));
        entries.AddRange((await documents.Select(i => new
            {
                i.InvoiceDate,
                i.InvoiceNumber,
                i.InvoiceCategory,
                i.BillingYear,
                i.BillingMonth,
                i.TotalAmount,
            }).ToListAsync(cancellationToken))
            .Select(i => i.InvoiceCategory == InvoiceCategory.CreditNote
                ? new Entry(i.InvoiceDate, 1, "Credit note", i.InvoiceNumber, $"Credit note for {ReportPeriods.Describe(i.BillingYear, i.BillingMonth)}", 0, i.TotalAmount)
                : new Entry(i.InvoiceDate, 1, InvoiceReportQueries.Label(i.InvoiceCategory), i.InvoiceNumber,
                    $"{SplitWords(i.InvoiceCategory.ToString())} for {ReportPeriods.Describe(i.BillingYear, i.BillingMonth)}", i.TotalAmount, 0)));
        entries.AddRange((await (from payment in db.InvoicePayments.AsNoTracking()
                                 join invoice in documents on payment.InvoiceId equals invoice.Id
                                 where payment.PaymentDate <= to
                                 select new { payment.PaymentDate, payment.PaymentMode, payment.Reference, payment.Amount, invoice.InvoiceNumber })
                .ToListAsync(cancellationToken))
            .Select(p => new Entry(p.PaymentDate, 2, "Payment", p.Reference ?? string.Empty,
                $"{SplitWords(p.PaymentMode.ToString())} against {p.InvoiceNumber}", 0, p.Amount)));

        var broughtForward = entries.Where(e => e.Date < from).Sum(e => e.Debit - e.Credit);
        var balance = broughtForward;
        var rows = new List<Dictionary<string, object?>>
        {
            new()
            {
                ["date"] = from,
                ["type"] = "Brought forward",
                ["reference"] = null,
                ["description"] = $"Balance before {from:dd-MMM-yyyy}",
                ["debit"] = null,
                ["credit"] = null,
                ["balance"] = broughtForward,
            },
        };
        foreach (var entry in entries.Where(e => e.Date >= from).OrderBy(e => e.Date).ThenBy(e => e.Order).ThenBy(e => e.Reference))
        {
            balance += entry.Debit - entry.Credit;
            rows.Add(new Dictionary<string, object?>
            {
                ["date"] = entry.Date,
                ["type"] = entry.Type,
                ["reference"] = entry.Reference,
                ["description"] = entry.Description,
                ["debit"] = entry.Debit == 0 ? null : entry.Debit,
                ["credit"] = entry.Credit == 0 ? null : entry.Credit,
                ["balance"] = balance,
            });
        }

        var scope = await lookups.ScopeAsync(query, ReportPeriods.Describe(from, to), cancellationToken);
        var direction = balance > 0 ? "receivable" : balance < 0 ? "in advance" : "settled";
        return new ReportData(
            $"{scope} · closing balance {IndianCurrency.Format(Math.Abs(balance))} {direction}",
            [
                new("date", "Date", Date),
                new("type", "Type"),
                new("reference", "Reference"),
                new("description", "Description"),
                new("debit", "Debit", Money, true),
                new("credit", "Credit", Money, true),
                new("balance", "Balance", Money),
            ],
            rows);
    }

    private static string SplitWords(string value) => System.Text.RegularExpressions.Regex.Replace(value, "([a-z])([A-Z])", "$1 $2");
}
