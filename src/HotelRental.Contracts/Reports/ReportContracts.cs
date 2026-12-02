namespace HotelRental.Contracts.Reports;

/// <summary>How the UI and exporters format a column value.</summary>
public static class ReportColumnTypes
{
    public const string Text = "Text";
    public const string Money = "Money";
    public const string Number = "Number";
    public const string Date = "Date";
    public const string DateTime = "DateTime";
    public const string Status = "Status";
}

/// <summary>Filters a report accepts; the UI renders only these.</summary>
public static class ReportFilters
{
    public const string Hotel = "hotel";
    public const string Tenant = "tenant";
    public const string TenantRequired = "tenantRequired";
    public const string DateRange = "dateRange";
    public const string Month = "month";
    public const string AsOf = "asOf";
    public const string Status = "status";
    public const string IncludeCancelled = "includeCancelled";
}

public sealed record ReportColumn(string Key, string Title, string Type = ReportColumnTypes.Text, bool Total = false, bool InPdf = true);

public sealed record ReportDefinitionResponse(
    string Code,
    string Title,
    string Description,
    string Category,
    IReadOnlyList<string> Filters,
    IReadOnlyList<string> StatusOptions);

public sealed class ReportQuery
{
    public Guid? HotelId { get; set; }
    public Guid? TenantId { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    public int? BillingYear { get; set; }
    public int? BillingMonth { get; set; }
    public DateOnly? AsOfDate { get; set; }
    public string? Status { get; set; }
    public bool IncludeCancelled { get; set; }
}

public sealed record ReportResult(
    string Code,
    string Title,
    string Subtitle,
    IReadOnlyList<ReportColumn> Columns,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows,
    IReadOnlyDictionary<string, decimal> Totals,
    int RowCount,
    bool Truncated,
    DateTimeOffset GeneratedAt);
