using System.Globalization;
using System.Text;
using HotelRental.Application.Abstractions;
using HotelRental.Application.Auditing;
using HotelRental.Application.Common;
using HotelRental.Contracts.Reports;
using HotelRental.Domain.Auditing;
using HotelRental.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Reports;

public sealed record ReportData(
    string Subtitle,
    IReadOnlyList<ReportColumn> Columns,
    IReadOnlyList<Dictionary<string, object?>> Rows,
    bool Truncated = false,
    IReadOnlyDictionary<string, decimal>? Totals = null);

public interface IReport
{
    string Code { get; }
    string Title { get; }
    string Description { get; }
    string Category { get; }

    /// <summary>Permission (authorization policy) required in addition to Reports.View.</summary>
    string? ExtraPermission => null;

    IReadOnlyList<string> Filters { get; }
    IReadOnlyList<string> StatusOptions => [];

    Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken);
}

public sealed record ReportFile(byte[] Content, string ContentType, string FileName);

public interface IReportExporter
{
    string Format { get; }
    string ContentType { get; }
    string Extension { get; }
    byte[] Export(ReportResult result);
}

public interface IReportService
{
    IReadOnlyList<IReport> Reports { get; }
    IReport Find(string code);
    Task<ReportResult> RunAsync(IReport report, ReportQuery query, CancellationToken cancellationToken);
    Task<ReportFile> ExportAsync(IReport report, ReportQuery query, string format, CancellationToken cancellationToken);
}

public static class ReportCategories
{
    public const string Billing = "Billing";
    public const string Gst = "GST";
    public const string Receivables = "Receivables";
    public const string Operations = "Operations";
    public const string Masters = "Masters";
    public const string Audit = "Audit";
}

internal sealed class ReportService(
    IEnumerable<IReport> reports,
    IEnumerable<IReportExporter> exporters,
    IAuditService auditService,
    TimeProvider timeProvider) : IReportService
{
    public IReadOnlyList<IReport> Reports { get; } = reports.ToList();

    public IReport Find(string code) =>
        Reports.FirstOrDefault(r => string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase)) ?? throw new NotFoundException("Report", code);

    public async Task<ReportResult> RunAsync(IReport report, ReportQuery query, CancellationToken cancellationToken)
    {
        var data = await report.BuildAsync(query, cancellationToken);
        var totals = data.Totals ?? data.Columns
            .Where(c => c.Total)
            .ToDictionary(c => c.Key, c => data.Rows.Sum(row => row.TryGetValue(c.Key, out var value) && value is decimal amount ? amount : 0m));
        return new ReportResult(report.Code, report.Title, data.Subtitle, data.Columns, data.Rows, totals, data.Rows.Count, data.Truncated,
            timeProvider.GetUtcNow());
    }

    public async Task<ReportFile> ExportAsync(IReport report, ReportQuery query, string format, CancellationToken cancellationToken)
    {
        var exporter = exporters.FirstOrDefault(e => string.Equals(e.Format, format, StringComparison.OrdinalIgnoreCase))
                       ?? throw new BusinessRuleException($"Unsupported export format '{format}'. Use csv, xlsx or pdf.");
        var result = await RunAsync(report, query, cancellationToken);
        var content = exporter.Export(result);
        var stamp = HotelClock.Now(ReportPeriods.TimeZone, timeProvider).ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
        await auditService.WriteAsync(new AuditEvent("Report", report.Code, AuditActions.ReportExport,
            Reason: $"{exporter.Format.ToUpperInvariant()} export, {result.RowCount} rows. {result.Subtitle}"), cancellationToken);
        return new ReportFile(content, exporter.ContentType, $"{report.Code}-{stamp}.{exporter.Extension}");
    }
}

/// <summary>Default periods use the hotels' business time zone so "this month" matches invoice dates.</summary>
public static class ReportPeriods
{
    public const string TimeZone = "Asia/Kolkata";
    public const int MaxRows = 20_000;

    public static (DateOnly From, DateOnly To) Range(ReportQuery query, TimeProvider timeProvider)
    {
        var today = HotelClock.Today(TimeZone, timeProvider);
        var anchor = query.FromDate ?? query.ToDate ?? today;
        var from = query.FromDate ?? new DateOnly(anchor.Year, anchor.Month, 1);
        var to = query.ToDate ?? new DateOnly(from.Year, from.Month, 1).AddMonths(1).AddDays(-1);
        if (from > to)
        {
            throw new BusinessRuleException("The start date must be on or before the end date.");
        }

        if (to.DayNumber - from.DayNumber > 3_660)
        {
            throw new BusinessRuleException("The date range cannot exceed ten years.");
        }

        return (from, to);
    }

    public static (int Year, int Month) Month(ReportQuery query, TimeProvider timeProvider)
    {
        var today = HotelClock.Today(TimeZone, timeProvider);
        var year = query.BillingYear ?? today.Year;
        var month = query.BillingMonth ?? today.Month;
        if (year is < 2000 or > 2100 || month is < 1 or > 12)
        {
            throw new BusinessRuleException("Choose a valid billing month.");
        }

        return (year, month);
    }

    public static DateOnly AsOf(ReportQuery query, TimeProvider timeProvider) => query.AsOfDate ?? HotelClock.Today(TimeZone, timeProvider);

    /// <summary>UTC bounds of whole local days; PostgreSQL timestamptz parameters must be UTC.</summary>
    public static (DateTimeOffset FromUtc, DateTimeOffset ToUtcExclusive) UtcBounds(DateOnly from, DateOnly to)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(TimeZone);
        DateTimeOffset Start(DateOnly day)
        {
            var local = day.ToDateTime(TimeOnly.MinValue);
            return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
        }

        return (Start(from), Start(to.AddDays(1)));
    }

    public static string Describe(DateOnly from, DateOnly to) =>
        string.Create(CultureInfo.InvariantCulture, $"{from:dd-MMM-yyyy} to {to:dd-MMM-yyyy}");

    public static string Describe(int year, int month) => new DateOnly(year, month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    public static TEnum? ParseStatus<TEnum>(string? value) where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return Enum.TryParse<TEnum>(value, true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw new BusinessRuleException($"Unknown status '{value}'.");
    }

    public static async Task<List<T>> TakeCappedAsync<T>(IQueryable<T> query, CancellationToken cancellationToken) =>
        await query.Take(MaxRows + 1).ToListAsync(cancellationToken);
}

/// <summary>Shared look-ups and subtitle text for report filters.</summary>
internal sealed class ReportLookups(IApplicationDbContext db)
{
    public async Task<Dictionary<Guid, (string Name, string Gstin)>> TenantsAsync(CancellationToken cancellationToken) =>
        await db.Tenants.AsNoTracking().IgnoreQueryFilters()
            .Select(t => new { t.Id, t.DisplayName, t.GstNumber })
            .ToDictionaryAsync(t => t.Id, t => (t.DisplayName, t.GstNumber ?? string.Empty), cancellationToken);

    public async Task<Dictionary<Guid, string>> HotelsAsync(CancellationToken cancellationToken) =>
        await db.Hotels.AsNoTracking().IgnoreQueryFilters().ToDictionaryAsync(h => h.Id, h => h.DisplayName, cancellationToken);

    public async Task<string> ScopeAsync(ReportQuery query, string period, CancellationToken cancellationToken)
    {
        var parts = new List<string> { period };
        if (query.HotelId is { } hotelId)
        {
            parts.Add(await db.Hotels.AsNoTracking().IgnoreQueryFilters().Where(h => h.Id == hotelId).Select(h => h.DisplayName).FirstOrDefaultAsync(cancellationToken)
                      ?? throw new NotFoundException("Hotel", hotelId));
        }

        if (query.TenantId is { } tenantId)
        {
            parts.Add(await db.Tenants.AsNoTracking().IgnoreQueryFilters().Where(t => t.Id == tenantId).Select(t => t.DisplayName).FirstOrDefaultAsync(cancellationToken)
                      ?? throw new NotFoundException("Tenant", tenantId));
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            parts.Add($"Status: {query.Status}");
        }

        return string.Join(" · ", parts);
    }
}

internal sealed class CsvReportExporter : IReportExporter
{
    public string Format => "csv";
    public string ContentType => "text/csv";
    public string Extension => "csv";

    public byte[] Export(ReportResult result)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(',', result.Columns.Select(c => Escape(c.Title))));
        foreach (var row in result.Rows)
        {
            builder.AppendLine(string.Join(',', result.Columns.Select(c => Escape(FormatValue(row.GetValueOrDefault(c.Key), c.Type)))));
        }

        if (result.Totals.Count > 0)
        {
            builder.AppendLine(string.Join(',', result.Columns.Select((c, index) =>
                result.Totals.TryGetValue(c.Key, out var total) ? Escape(FormatValue(total, c.Type)) : index == 0 ? "Total" : string.Empty)));
        }

        // BOM so Excel opens UTF-8 (₹, Indian names) correctly.
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(builder.ToString())).ToArray();
    }

    internal static string FormatValue(object? value, string type) => value switch
    {
        null => string.Empty,
        decimal amount when type == ReportColumnTypes.Money => amount.ToString("0.00", CultureInfo.InvariantCulture),
        decimal number => number.ToString("0.###", CultureInfo.InvariantCulture),
        int number => number.ToString(CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTimeOffset moment => TimeZoneInfo.ConvertTime(moment, TimeZoneInfo.FindSystemTimeZoneById(ReportPeriods.TimeZone))
            .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        bool flag => flag ? "Yes" : "No",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
    };

    /// <summary>Quotes fields and neutralises spreadsheet formulas (CSV injection).</summary>
    internal static string Escape(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' && !IsPlainNumber(value))
        {
            value = "'" + value;
        }

        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : value;
    }

    private static bool IsPlainNumber(string value) =>
        decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _);
}
