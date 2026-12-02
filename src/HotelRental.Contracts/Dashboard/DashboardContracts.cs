namespace HotelRental.Contracts.Dashboard;

public sealed record DashboardExecution(Guid Id, string JobName, string Status, DateTimeOffset StartedAt, int? BillingYear, int? BillingMonth, int TotalInvoices);

public sealed record DashboardTrendPoint(int Year, int Month, decimal Invoiced, decimal Collected);

public sealed record DashboardResponse
{
    public int BillingYear { get; init; }
    public int BillingMonth { get; init; }
    public int ActiveHotels { get; init; }
    public int ActiveTenants { get; init; }
    public int ActiveAgreements { get; init; }
    public int InvoiceCount { get; init; }
    public int AwaitingEmailCount { get; init; }
    public int SentCount { get; init; }
    public int FailedEmails { get; init; }
    public int PendingElectricity { get; init; }
    public decimal MonthlyTaxableAmount { get; init; }
    public decimal MonthlyTaxAmount { get; init; }
    public decimal MonthlyInvoiceTotal { get; init; }
    public decimal CollectedThisMonth { get; init; }
    public decimal OutstandingAmount { get; init; }
    public int OutstandingCount { get; init; }
    public decimal OverdueAmount { get; init; }
    public int OverdueCount { get; init; }
    public bool WorkerOnline { get; init; }
    public DateTimeOffset? NextScheduledRun { get; init; }
    public DashboardExecution? LastExecution { get; init; }
    public IReadOnlyList<DashboardTrendPoint> Trend { get; init; } = [];
    public IReadOnlyList<string> Warnings { get; init; } = [];
}
