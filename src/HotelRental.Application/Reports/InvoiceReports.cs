using HotelRental.Application.Abstractions;
using HotelRental.Contracts.Reports;
using HotelRental.Domain.Invoices;
using Microsoft.EntityFrameworkCore;
using static HotelRental.Contracts.Reports.ReportColumnTypes;
using InvoiceCategory = HotelRental.Domain.Billing.InvoiceCategory;
using TaxMode = HotelRental.Domain.Billing.TaxMode;

namespace HotelRental.Application.Reports;

internal static class InvoiceReportQueries
{
    public static IQueryable<Invoice> Scoped(IApplicationDbContext db, ReportQuery query)
    {
        var invoices = db.Invoices.AsNoTracking();
        if (query.HotelId is { } hotelId)
        {
            invoices = invoices.Where(i => i.HotelId == hotelId);
        }

        if (query.TenantId is { } tenantId)
        {
            invoices = invoices.Where(i => i.TenantId == tenantId);
        }

        return invoices;
    }

    public static IQueryable<Invoice> NotVoid(this IQueryable<Invoice> invoices) =>
        invoices.Where(i => i.InvoiceStatus != InvoiceStatus.Cancelled && i.InvoiceStatus != InvoiceStatus.Replaced);

    /// <summary>Credit notes reduce taxable value and tax, so they are reported as negative amounts.</summary>
    public static decimal Signed(decimal amount, InvoiceCategory category) => category == InvoiceCategory.CreditNote ? -amount : amount;

    public static string Label(InvoiceCategory category) => category switch
    {
        InvoiceCategory.CreditNote => "Credit note",
        InvoiceCategory.DebitNote => "Debit note",
        _ => "Invoice",
    };
}

internal sealed class InvoiceRegisterReport(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider) : IReport
{
    public string Code => "invoice-register";
    public string Title => "Monthly invoice register";
    public string Description => "Every invoice and note issued for a billing month with GST split, payments and balance.";
    public string Category => ReportCategories.Billing;
    public IReadOnlyList<string> Filters => [ReportFilters.Month, ReportFilters.Hotel, ReportFilters.Tenant, ReportFilters.Status, ReportFilters.IncludeCancelled];
    public IReadOnlyList<string> StatusOptions => Enum.GetNames<InvoiceStatus>();

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var (year, month) = ReportPeriods.Month(query, timeProvider);
        var status = ReportPeriods.ParseStatus<InvoiceStatus>(query.Status);
        var invoices = InvoiceReportQueries.Scoped(db, query).Where(i => i.BillingYear == year && i.BillingMonth == month);
        if (status is { } wanted)
        {
            invoices = invoices.Where(i => i.InvoiceStatus == wanted);
        }
        else if (!query.IncludeCancelled)
        {
            invoices = invoices.NotVoid();
        }

        var list = await ReportPeriods.TakeCappedAsync(invoices.OrderBy(i => i.InvoiceDate).ThenBy(i => i.InvoiceNumber), cancellationToken);
        var tenants = await lookups.TenantsAsync(cancellationToken);
        var hotels = await lookups.HotelsAsync(cancellationToken);
        var agreementIds = list.Where(i => i.RentalAgreementId != null).Select(i => i.RentalAgreementId!.Value).Distinct().ToList();
        var agreements = await db.RentalAgreements.AsNoTracking().IgnoreQueryFilters()
            .Where(a => agreementIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.AgreementNumber, cancellationToken);

        var rows = list.Take(ReportPeriods.MaxRows).Select(i => new Dictionary<string, object?>
        {
            ["invoiceNumber"] = i.InvoiceNumber,
            ["invoiceDate"] = i.InvoiceDate,
            ["dueDate"] = i.DueDate,
            ["type"] = InvoiceReportQueries.Label(i.InvoiceCategory),
            ["tenant"] = tenants.GetValueOrDefault(i.TenantId).Name,
            ["tenantGstin"] = i.TenantGstNumberSnapshot,
            ["hotel"] = hotels.GetValueOrDefault(i.HotelId),
            ["agreement"] = i.RentalAgreementId is { } id ? agreements.GetValueOrDefault(id) : null,
            ["taxable"] = InvoiceReportQueries.Signed(i.TaxableAmount, i.InvoiceCategory),
            ["cgst"] = InvoiceReportQueries.Signed(i.CgstAmount, i.InvoiceCategory),
            ["sgst"] = InvoiceReportQueries.Signed(i.SgstAmount, i.InvoiceCategory),
            ["igst"] = InvoiceReportQueries.Signed(i.IgstAmount, i.InvoiceCategory),
            ["rounding"] = InvoiceReportQueries.Signed(i.RoundingAdjustment, i.InvoiceCategory),
            ["total"] = InvoiceReportQueries.Signed(i.TotalAmount, i.InvoiceCategory),
            ["paid"] = i.AmountPaid,
            ["balance"] = i.BalanceAmount,
            ["status"] = i.InvoiceStatus.ToString(),
        }).ToList();

        string[] money = ["taxable", "cgst", "sgst", "igst", "rounding", "total", "paid", "balance"];
        var counted = rows.Where(r => r["status"] is not (nameof(InvoiceStatus.Cancelled) or nameof(InvoiceStatus.Replaced))).ToList();
        var totals = money.ToDictionary(key => key, key => counted.Sum(r => (decimal)r[key]!));
        var scope = await lookups.ScopeAsync(query, ReportPeriods.Describe(year, month), cancellationToken);
        return new ReportData(
            query.IncludeCancelled ? $"{scope} · totals exclude cancelled and replaced invoices" : scope,
            [
                new("invoiceNumber", "Invoice"),
                new("invoiceDate", "Date", Date),
                new("dueDate", "Due", Date, InPdf: false),
                new("type", "Type", InPdf: false),
                new("tenant", "Tenant"),
                new("tenantGstin", "Tenant GSTIN", InPdf: false),
                new("hotel", "Hotel", InPdf: false),
                new("agreement", "Agreement", InPdf: false),
                new("taxable", "Taxable", Money, true),
                new("cgst", "CGST", Money, true),
                new("sgst", "SGST", Money, true),
                new("igst", "IGST", Money, true),
                new("rounding", "Rounding", Money, true, InPdf: false),
                new("total", "Total", Money, true),
                new("paid", "Paid", Money, true, InPdf: false),
                new("balance", "Balance", Money, true),
                new("status", "Status", Status),
            ],
            rows,
            list.Count > ReportPeriods.MaxRows,
            totals);
    }
}

internal sealed class HotelInvoiceReport(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider) : IReport
{
    public string Code => "hotel-invoices";
    public string Title => "Hotel-wise invoice summary";
    public string Description => "Invoice count, taxable value, GST, collections and balance for each hotel.";
    public string Category => ReportCategories.Billing;
    public IReadOnlyList<string> Filters => [ReportFilters.DateRange, ReportFilters.Hotel];

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var (from, to) = ReportPeriods.Range(query, timeProvider);
        var groups = await InvoiceReportQueries.Scoped(db, query).NotVoid()
            .Where(i => i.InvoiceDate >= from && i.InvoiceDate <= to)
            .GroupBy(i => new { i.HotelId, Credit = i.InvoiceCategory == InvoiceCategory.CreditNote })
            .Select(g => new
            {
                g.Key.HotelId,
                g.Key.Credit,
                Count = g.Count(),
                Taxable = g.Sum(i => i.TaxableAmount),
                Cgst = g.Sum(i => i.CgstAmount),
                Sgst = g.Sum(i => i.SgstAmount),
                Igst = g.Sum(i => i.IgstAmount),
                Total = g.Sum(i => i.TotalAmount),
                Paid = g.Sum(i => i.AmountPaid),
                Balance = g.Sum(i => i.BalanceAmount),
            })
            .ToListAsync(cancellationToken);
        var hotels = await lookups.HotelsAsync(cancellationToken);

        var rows = groups.GroupBy(g => g.HotelId).Select(h => new Dictionary<string, object?>
        {
            ["hotel"] = hotels.GetValueOrDefault(h.Key),
            ["invoices"] = h.Where(g => !g.Credit).Sum(g => g.Count),
            ["creditNotes"] = h.Where(g => g.Credit).Sum(g => g.Count),
            ["taxable"] = h.Sum(g => g.Credit ? -g.Taxable : g.Taxable),
            ["cgst"] = h.Sum(g => g.Credit ? -g.Cgst : g.Cgst),
            ["sgst"] = h.Sum(g => g.Credit ? -g.Sgst : g.Sgst),
            ["igst"] = h.Sum(g => g.Credit ? -g.Igst : g.Igst),
            ["total"] = h.Sum(g => g.Credit ? -g.Total : g.Total),
            ["paid"] = h.Sum(g => g.Paid),
            ["balance"] = h.Sum(g => g.Balance),
        }).OrderBy(r => r["hotel"] as string).ToList();

        return new ReportData(
            await lookups.ScopeAsync(query, ReportPeriods.Describe(from, to), cancellationToken) + " · credit notes deducted",
            [
                new("hotel", "Hotel"),
                new("invoices", "Invoices", Number),
                new("creditNotes", "Credit notes", Number),
                new("taxable", "Taxable", Money, true),
                new("cgst", "CGST", Money, true),
                new("sgst", "SGST", Money, true),
                new("igst", "IGST", Money, true),
                new("total", "Total", Money, true),
                new("paid", "Collected", Money, true),
                new("balance", "Balance", Money, true),
            ],
            rows);
    }
}

internal sealed class TenantInvoiceReport(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider) : IReport
{
    public string Code => "tenant-invoices";
    public string Title => "Tenant-wise invoice summary";
    public string Description => "Billing, collections and balance for each tenant over a period.";
    public string Category => ReportCategories.Billing;
    public IReadOnlyList<string> Filters => [ReportFilters.DateRange, ReportFilters.Hotel, ReportFilters.Tenant];

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var (from, to) = ReportPeriods.Range(query, timeProvider);
        var groups = await InvoiceReportQueries.Scoped(db, query).NotVoid()
            .Where(i => i.InvoiceDate >= from && i.InvoiceDate <= to)
            .GroupBy(i => new { i.TenantId, Credit = i.InvoiceCategory == InvoiceCategory.CreditNote })
            .Select(g => new
            {
                g.Key.TenantId,
                g.Key.Credit,
                Count = g.Count(),
                Taxable = g.Sum(i => i.TaxableAmount),
                Tax = g.Sum(i => i.CgstAmount + i.SgstAmount + i.IgstAmount),
                Total = g.Sum(i => i.TotalAmount),
                Paid = g.Sum(i => i.AmountPaid),
                Balance = g.Sum(i => i.BalanceAmount),
            })
            .ToListAsync(cancellationToken);
        var tenants = await lookups.TenantsAsync(cancellationToken);

        var rows = groups.GroupBy(g => g.TenantId).Select(t => new Dictionary<string, object?>
        {
            ["tenant"] = tenants.GetValueOrDefault(t.Key).Name,
            ["gstin"] = tenants.GetValueOrDefault(t.Key).Gstin,
            ["invoices"] = t.Where(g => !g.Credit).Sum(g => g.Count),
            ["taxable"] = t.Sum(g => g.Credit ? -g.Taxable : g.Taxable),
            ["tax"] = t.Sum(g => g.Credit ? -g.Tax : g.Tax),
            ["total"] = t.Sum(g => g.Credit ? -g.Total : g.Total),
            ["paid"] = t.Sum(g => g.Paid),
            ["balance"] = t.Sum(g => g.Balance),
        }).OrderBy(r => r["tenant"] as string).ToList();

        return new ReportData(
            await lookups.ScopeAsync(query, ReportPeriods.Describe(from, to), cancellationToken) + " · credit notes deducted",
            [
                new("tenant", "Tenant"),
                new("gstin", "GSTIN"),
                new("invoices", "Invoices", Number),
                new("taxable", "Taxable", Money, true),
                new("tax", "GST", Money, true),
                new("total", "Total", Money, true),
                new("paid", "Collected", Money, true),
                new("balance", "Balance", Money, true),
            ],
            rows);
    }
}

internal sealed class ChargeTypeInvoiceReport(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider) : IReport
{
    public string Code => "charge-type-invoices";
    public string Title => "Charge-type-wise billing";
    public string Description => "Rent, maintenance, water, tower, electricity and other charges billed, with GST.";
    public string Category => ReportCategories.Billing;
    public IReadOnlyList<string> Filters => [ReportFilters.DateRange, ReportFilters.Hotel, ReportFilters.Tenant];

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var (from, to) = ReportPeriods.Range(query, timeProvider);
        var invoices = InvoiceReportQueries.Scoped(db, query).NotVoid().Where(i => i.InvoiceDate >= from && i.InvoiceDate <= to);
        var groups = await (from line in db.InvoiceLines.AsNoTracking()
                            join invoice in invoices on line.InvoiceId equals invoice.Id
                            group line by new { line.ChargeTypeId, Category = invoice.InvoiceCategory } into g
                            select new
                            {
                                g.Key.ChargeTypeId,
                                g.Key.Category,
                                Lines = g.Count(),
                                Taxable = g.Sum(l => l.TaxableAmount),
                                Cgst = g.Sum(l => l.CgstAmount),
                                Sgst = g.Sum(l => l.SgstAmount),
                                Igst = g.Sum(l => l.IgstAmount),
                                Total = g.Sum(l => l.TotalAmount),
                            })
            .ToListAsync(cancellationToken);
        var chargeTypes = await db.ChargeTypes.AsNoTracking().IgnoreQueryFilters()
            .ToDictionaryAsync(c => c.Id, c => (c.Name, c.SacCode, c.DisplayOrder), cancellationToken);

        var rows = groups
            .GroupBy(g => g.Category == InvoiceCategory.CreditNote ? "Credit notes"
                : g.ChargeTypeId is { } id && chargeTypes.TryGetValue(id, out var type) ? type.Name
                : g.Category == InvoiceCategory.DebitNote ? "Debit notes" : "Other")
            .Select(c =>
            {
                var sample = c.First();
                var sign = sample.Category == InvoiceCategory.CreditNote ? -1 : 1;
                var known = sample.ChargeTypeId is { } typeId && chargeTypes.ContainsKey(typeId) ? chargeTypes[typeId] : default;
                return new Dictionary<string, object?>
                {
                    ["charge"] = c.Key,
                    ["sac"] = known.SacCode,
                    ["order"] = sign < 0 ? int.MaxValue : known.Name is null ? int.MaxValue - 1 : known.DisplayOrder,
                    ["lines"] = c.Sum(g => g.Lines),
                    ["taxable"] = sign * c.Sum(g => g.Taxable),
                    ["cgst"] = sign * c.Sum(g => g.Cgst),
                    ["sgst"] = sign * c.Sum(g => g.Sgst),
                    ["igst"] = sign * c.Sum(g => g.Igst),
                    ["total"] = sign * c.Sum(g => g.Total),
                };
            })
            .OrderBy(r => (int)r["order"]!).ThenBy(r => r["charge"] as string)
            .ToList();
        rows.ForEach(r => r.Remove("order"));

        return new ReportData(
            await lookups.ScopeAsync(query, ReportPeriods.Describe(from, to), cancellationToken) + " · line totals before invoice rounding",
            [
                new("charge", "Charge"),
                new("sac", "SAC"),
                new("lines", "Lines", Number),
                new("taxable", "Taxable", Money, true),
                new("cgst", "CGST", Money, true),
                new("sgst", "SGST", Money, true),
                new("igst", "IGST", Money, true),
                new("total", "Total", Money, true),
            ],
            rows);
    }
}

internal sealed class GstSummaryReport(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider) : IReport
{
    public string Code => "gst-summary";
    public string Title => "GST summary";
    public string Description => "Taxable value and output CGST, SGST and IGST by hotel GSTIN and month, net of credit notes.";
    public string Category => ReportCategories.Gst;
    public IReadOnlyList<string> Filters => [ReportFilters.DateRange, ReportFilters.Hotel];

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var (from, to) = ReportPeriods.Range(query, timeProvider);
        var groups = await InvoiceReportQueries.Scoped(db, query).NotVoid()
            .Where(i => i.InvoiceDate >= from && i.InvoiceDate <= to)
            .GroupBy(i => new
            {
                i.HotelId,
                Gstin = i.HotelGstNumberSnapshot,
                i.InvoiceDate.Year,
                i.InvoiceDate.Month,
                Credit = i.InvoiceCategory == InvoiceCategory.CreditNote,
            })
            .Select(g => new
            {
                g.Key.HotelId,
                g.Key.Gstin,
                g.Key.Year,
                g.Key.Month,
                g.Key.Credit,
                Count = g.Count(),
                Taxable = g.Sum(i => i.TaxableAmount),
                Cgst = g.Sum(i => i.CgstAmount),
                Sgst = g.Sum(i => i.SgstAmount),
                Igst = g.Sum(i => i.IgstAmount),
                Total = g.Sum(i => i.TotalAmount),
            })
            .ToListAsync(cancellationToken);
        var hotels = await lookups.HotelsAsync(cancellationToken);

        var rows = groups.GroupBy(g => new { g.HotelId, g.Gstin, g.Year, g.Month })
            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month).ThenBy(g => hotels.GetValueOrDefault(g.Key.HotelId))
            .Select(g =>
            {
                var cgst = Net(g.Select(x => (x.Credit, x.Cgst)));
                var sgst = Net(g.Select(x => (x.Credit, x.Sgst)));
                var igst = Net(g.Select(x => (x.Credit, x.Igst)));
                return new Dictionary<string, object?>
                {
                    ["month"] = ReportPeriods.Describe(g.Key.Year, g.Key.Month),
                    ["hotel"] = hotels.GetValueOrDefault(g.Key.HotelId),
                    ["gstin"] = g.Key.Gstin,
                    ["documents"] = g.Where(x => !x.Credit).Sum(x => x.Count),
                    ["creditNotes"] = g.Where(x => x.Credit).Sum(x => x.Count),
                    ["taxable"] = Net(g.Select(x => (x.Credit, x.Taxable))),
                    ["cgst"] = cgst,
                    ["sgst"] = sgst,
                    ["igst"] = igst,
                    ["tax"] = cgst + sgst + igst,
                    ["total"] = Net(g.Select(x => (x.Credit, x.Total))),
                };
            }).ToList();

        return new ReportData(
            await lookups.ScopeAsync(query, ReportPeriods.Describe(from, to), cancellationToken) + " · by invoice date",
            [
                new("month", "Month"),
                new("hotel", "Hotel"),
                new("gstin", "GSTIN"),
                new("documents", "Invoices", Number),
                new("creditNotes", "Credit notes", Number),
                new("taxable", "Taxable value", Money, true),
                new("cgst", "CGST", Money, true),
                new("sgst", "SGST", Money, true),
                new("igst", "IGST", Money, true),
                new("tax", "Total GST", Money, true),
                new("total", "Invoice value", Money, true),
            ],
            rows);
    }

    private static decimal Net(IEnumerable<(bool Credit, decimal Value)> values) => values.Sum(v => v.Credit ? -v.Value : v.Value);
}

internal sealed class GstDetailReport(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider) : IReport
{
    public string Code => "gst-detail";
    public string Title => "CGST / SGST / IGST register";
    public string Description => "Invoice-wise and rate-wise tax detail with tenant GSTIN and place of supply (GSTR-1 working).";
    public string Category => ReportCategories.Gst;
    public IReadOnlyList<string> Filters => [ReportFilters.DateRange, ReportFilters.Hotel, ReportFilters.Tenant];

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var (from, to) = ReportPeriods.Range(query, timeProvider);
        var invoices = InvoiceReportQueries.Scoped(db, query).NotVoid().Where(i => i.InvoiceDate >= from && i.InvoiceDate <= to);
        var grouped = from line in db.InvoiceLines.AsNoTracking()
                      join invoice in invoices on line.InvoiceId equals invoice.Id
                      group line by new
                      {
                          invoice.Id,
                          invoice.InvoiceNumber,
                          invoice.InvoiceDate,
                          invoice.InvoiceCategory,
                          invoice.TenantId,
                          invoice.TenantGstNumberSnapshot,
                          invoice.PlaceOfSupply,
                          invoice.TaxMode,
                          Rate = line.CgstRate + line.SgstRate + line.IgstRate,
                      }
                      into g
                      orderby g.Key.InvoiceDate, g.Key.InvoiceNumber, g.Key.Rate
                      select new
                      {
                          g.Key.InvoiceNumber,
                          g.Key.InvoiceDate,
                          g.Key.InvoiceCategory,
                          g.Key.TenantId,
                          g.Key.TenantGstNumberSnapshot,
                          g.Key.PlaceOfSupply,
                          g.Key.TaxMode,
                          g.Key.Rate,
                          Taxable = g.Sum(l => l.TaxableAmount),
                          Cgst = g.Sum(l => l.CgstAmount),
                          Sgst = g.Sum(l => l.SgstAmount),
                          Igst = g.Sum(l => l.IgstAmount),
                      };
        var list = await ReportPeriods.TakeCappedAsync(grouped, cancellationToken);
        var tenants = await lookups.TenantsAsync(cancellationToken);

        var rows = list.Take(ReportPeriods.MaxRows).Select(r =>
        {
            decimal S(decimal value) => InvoiceReportQueries.Signed(value, r.InvoiceCategory);
            return new Dictionary<string, object?>
            {
                ["invoiceNumber"] = r.InvoiceNumber,
                ["invoiceDate"] = r.InvoiceDate,
                ["type"] = InvoiceReportQueries.Label(r.InvoiceCategory),
                ["tenant"] = tenants.GetValueOrDefault(r.TenantId).Name,
                ["tenantGstin"] = string.IsNullOrEmpty(r.TenantGstNumberSnapshot) ? "Unregistered" : r.TenantGstNumberSnapshot,
                ["placeOfSupply"] = r.PlaceOfSupply,
                ["taxMode"] = r.TaxMode == TaxMode.InterState ? "Inter-state" : r.TaxMode == TaxMode.IntraState ? "Intra-state" : "Not applicable",
                ["rate"] = r.Rate,
                ["taxable"] = S(r.Taxable),
                ["cgst"] = S(r.Cgst),
                ["sgst"] = S(r.Sgst),
                ["igst"] = S(r.Igst),
                ["tax"] = S(r.Cgst + r.Sgst + r.Igst),
            };
        }).ToList();

        return new ReportData(
            await lookups.ScopeAsync(query, ReportPeriods.Describe(from, to), cancellationToken) + " · credit notes negative",
            [
                new("invoiceNumber", "Invoice"),
                new("invoiceDate", "Date", Date),
                new("type", "Type"),
                new("tenant", "Tenant"),
                new("tenantGstin", "Tenant GSTIN"),
                new("placeOfSupply", "Place of supply", InPdf: false),
                new("taxMode", "Supply", InPdf: false),
                new("rate", "GST %", Number),
                new("taxable", "Taxable", Money, true),
                new("cgst", "CGST", Money, true),
                new("sgst", "SGST", Money, true),
                new("igst", "IGST", Money, true),
                new("tax", "Total GST", Money, true),
            ],
            rows,
            list.Count > ReportPeriods.MaxRows);
    }
}
