using HotelRental.Application.Abstractions;
using HotelRental.Application.Electricity;
using HotelRental.Application.Security;
using HotelRental.Contracts.Reports;
using HotelRental.Domain.Email;
using HotelRental.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;
using static HotelRental.Contracts.Reports.ReportColumnTypes;

namespace HotelRental.Application.Reports;

internal abstract class EmailReportBase(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider) : IReport
{
    public abstract string Code { get; }
    public abstract string Title { get; }
    public abstract string Description { get; }
    public string Category => ReportCategories.Operations;
    public abstract IReadOnlyList<string> Filters { get; }
    public virtual IReadOnlyList<string> StatusOptions => [];

    protected abstract IQueryable<EmailOutbox> Restrict(IQueryable<EmailOutbox> outbox, ReportQuery query);

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var (from, to) = ReportPeriods.Range(query, timeProvider);
        var (fromUtc, toUtc) = ReportPeriods.UtcBounds(from, to);
        var outbox = Restrict(db.EmailOutbox.AsNoTracking().Where(o => o.CreatedAt >= fromUtc && o.CreatedAt < toUtc), query);
        if (query.HotelId is { } hotelId)
        {
            outbox = outbox.Where(o => o.HotelId == hotelId);
        }

        if (query.TenantId is { } tenantId)
        {
            outbox = outbox.Where(o => o.TenantId == tenantId);
        }

        var joined = from email in outbox
                     join invoice in db.Invoices.AsNoTracking() on email.InvoiceId equals (Guid?)invoice.Id into invoices
                     from invoice in invoices.DefaultIfEmpty()
                     orderby email.CreatedAt descending
                     select new
                     {
                         email.CreatedAt,
                         email.Purpose,
                         email.RecipientEmail,
                         email.CcAddresses,
                         email.Subject,
                         InvoiceNumber = invoice == null ? null : invoice.InvoiceNumber,
                         email.Status,
                         email.AttemptCount,
                         email.SentAt,
                         email.NextAttemptAt,
                         email.LastErrorCode,
                         email.SanitizedLastError,
                     };
        var list = await ReportPeriods.TakeCappedAsync(joined, cancellationToken);
        var rows = list.Take(ReportPeriods.MaxRows).Select(e => new Dictionary<string, object?>
        {
            ["queuedAt"] = e.CreatedAt,
            ["purpose"] = e.Purpose.ToString(),
            ["recipient"] = e.RecipientEmail,
            ["cc"] = e.CcAddresses,
            ["subject"] = e.Subject,
            ["invoiceNumber"] = e.InvoiceNumber,
            ["status"] = e.Status.ToString(),
            ["attempts"] = e.AttemptCount,
            ["sentAt"] = e.SentAt,
            ["nextAttempt"] = e.Status is EmailOutboxStatus.Pending or EmailOutboxStatus.Failed ? e.NextAttemptAt : null,
            ["error"] = string.IsNullOrEmpty(e.LastErrorCode) ? e.SanitizedLastError : $"{e.LastErrorCode}: {e.SanitizedLastError}",
        }).ToList();

        return new ReportData(await lookups.ScopeAsync(query, ReportPeriods.Describe(from, to), cancellationToken), Columns, rows,
            list.Count > ReportPeriods.MaxRows);
    }

    protected abstract IReadOnlyList<ReportColumn> Columns { get; }
}

internal sealed class EmailDeliveryReport(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider)
    : EmailReportBase(db, lookups, timeProvider)
{
    public override string Code => "email-delivery";
    public override string Title => "Email delivery";
    public override string Description => "Every email queued in a period with its delivery status and attempts.";
    public override IReadOnlyList<string> Filters => [ReportFilters.DateRange, ReportFilters.Hotel, ReportFilters.Tenant, ReportFilters.Status];
    public override IReadOnlyList<string> StatusOptions => Enum.GetNames<EmailOutboxStatus>();

    protected override IQueryable<EmailOutbox> Restrict(IQueryable<EmailOutbox> outbox, ReportQuery query) =>
        ReportPeriods.ParseStatus<EmailOutboxStatus>(query.Status) is { } status ? outbox.Where(o => o.Status == status) : outbox;

    protected override IReadOnlyList<ReportColumn> Columns =>
    [
        new("queuedAt", "Queued", ReportColumnTypes.DateTime),
        new("purpose", "Purpose", InPdf: false),
        new("recipient", "To"),
        new("cc", "CC", InPdf: false),
        new("subject", "Subject"),
        new("invoiceNumber", "Invoice", InPdf: false),
        new("status", "Status", Status),
        new("attempts", "Attempts", Number),
        new("sentAt", "Sent", ReportColumnTypes.DateTime),
        new("error", "Last error", InPdf: false),
    ];
}

internal sealed class FailedEmailReport(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider)
    : EmailReportBase(db, lookups, timeProvider)
{
    public override string Code => "failed-emails";
    public override string Title => "Failed emails";
    public override string Description => "Emails waiting for a retry or needing attention after all retries failed.";
    public override IReadOnlyList<string> Filters => [ReportFilters.DateRange, ReportFilters.Hotel, ReportFilters.Tenant];

    protected override IQueryable<EmailOutbox> Restrict(IQueryable<EmailOutbox> outbox, ReportQuery query) =>
        outbox.Where(o => o.Status == EmailOutboxStatus.Failed || o.Status == EmailOutboxStatus.DeadLetter);

    protected override IReadOnlyList<ReportColumn> Columns =>
    [
        new("queuedAt", "Queued", ReportColumnTypes.DateTime),
        new("recipient", "To"),
        new("invoiceNumber", "Invoice"),
        new("status", "Status", Status),
        new("attempts", "Attempts", Number),
        new("nextAttempt", "Next retry", ReportColumnTypes.DateTime),
        new("error", "Last error"),
    ];
}

internal sealed class PendingElectricityReport(IApplicationDbContext db, IElectricityService electricity, ReportLookups lookups, TimeProvider timeProvider)
    : IReport
{
    public string Code => "pending-electricity";
    public string Title => "Pending electricity entries";
    public string Description => "Tenants whose monthly electricity amount is missing, awaiting approval or misconfigured.";
    public string Category => ReportCategories.Operations;
    public IReadOnlyList<string> Filters => [ReportFilters.Month, ReportFilters.Hotel];

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var (year, month) = ReportPeriods.Month(query, timeProvider);
        var hotels = await db.Hotels.AsNoTracking()
            .Where(h => h.IsActive && (query.HotelId == null || h.Id == query.HotelId))
            .OrderBy(h => h.DisplayName)
            .Select(h => new { h.Id, h.DisplayName })
            .ToListAsync(cancellationToken);
        var rows = new List<Dictionary<string, object?>>();
        foreach (var hotel in hotels)
        {
            var workspace = await electricity.GetWorkspaceAsync(hotel.Id, year, month, cancellationToken);
            rows.AddRange(workspace.Rows
                .Where(r => r.ConfigurationIssue is not null || r.Status is "Pending" or "Entered")
                .Select(r => new Dictionary<string, object?>
                {
                    ["hotel"] = hotel.DisplayName,
                    ["tenant"] = r.TenantName,
                    ["unit"] = r.ShopOrUnitNumber,
                    ["agreement"] = r.AgreementNumber,
                    ["charge"] = r.ChargeTypeName,
                    ["status"] = r.ConfigurationIssue is null ? r.Status == "Entered" ? "Awaiting approval" : "Pending" : "Error",
                    ["issue"] = r.ConfigurationIssue,
                }));
        }

        return new ReportData(
            await lookups.ScopeAsync(query, ReportPeriods.Describe(year, month), cancellationToken),
            [
                new("hotel", "Hotel"),
                new("tenant", "Tenant"),
                new("unit", "Unit"),
                new("agreement", "Agreement"),
                new("charge", "Charge"),
                new("status", "Status", Status),
                new("issue", "Issue"),
            ],
            rows);
    }
}

internal sealed class SchedulerExecutionReport(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider) : IReport
{
    public string Code => "scheduler-executions";
    public string Title => "Scheduler executions";
    public string Description => "Billing and background job runs with outcome, counts and duration.";
    public string Category => ReportCategories.Operations;
    public IReadOnlyList<string> Filters => [ReportFilters.DateRange, ReportFilters.Status];
    public IReadOnlyList<string> StatusOptions => Enum.GetNames<ExecutionStatus>();

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var (from, to) = ReportPeriods.Range(query, timeProvider);
        var (fromUtc, toUtc) = ReportPeriods.UtcBounds(from, to);
        var executions = db.SchedulerExecutions.AsNoTracking().Where(e => e.ActualStartTime >= fromUtc && e.ActualStartTime < toUtc);
        if (ReportPeriods.ParseStatus<ExecutionStatus>(query.Status) is { } status)
        {
            executions = executions.Where(e => e.Status == status);
        }

        var list = await ReportPeriods.TakeCappedAsync(executions.OrderByDescending(e => e.ActualStartTime), cancellationToken);
        var rows = list.Take(ReportPeriods.MaxRows).Select(e => new Dictionary<string, object?>
        {
            ["startedAt"] = e.ActualStartTime,
            ["job"] = System.Text.RegularExpressions.Regex.Replace(e.JobName, "([a-z])([A-Z])", "$1 $2"),
            ["period"] = e.BillingYear is { } y && e.BillingMonth is { } m ? ReportPeriods.Describe(y, m) : null,
            ["trigger"] = e.TriggeredBy.ToString(),
            ["by"] = e.TriggeredByUserName,
            ["status"] = e.Status.ToString(),
            ["tenants"] = e.TotalTenants,
            ["failed"] = e.FailedTenants,
            ["invoices"] = e.TotalInvoices,
            ["emails"] = e.TotalEmails,
            ["seconds"] = e.CompletionTime is { } done ? Math.Round((decimal)(done - e.ActualStartTime).TotalSeconds, 1) : (decimal?)null,
            ["error"] = e.ErrorSummary,
        }).ToList();

        return new ReportData(
            await lookups.ScopeAsync(query, ReportPeriods.Describe(from, to), cancellationToken),
            [
                new("startedAt", "Started", ReportColumnTypes.DateTime),
                new("job", "Job"),
                new("period", "Billing month"),
                new("trigger", "Trigger"),
                new("by", "By", InPdf: false),
                new("status", "Status", Status),
                new("tenants", "Tenants", Number),
                new("failed", "Failed", Number),
                new("invoices", "Invoices", Number),
                new("emails", "Emails", Number),
                new("seconds", "Seconds", Number, InPdf: false),
                new("error", "Errors", InPdf: false),
            ],
            rows,
            list.Count > ReportPeriods.MaxRows);
    }
}

internal sealed class TenantMasterReport(IApplicationDbContext db, TimeProvider timeProvider) : IReport
{
    public string Code => "tenant-master";
    public string Title => "Tenant master";
    public string Description => "All tenants with tax registration, contact details and active agreements.";
    public string Category => ReportCategories.Masters;
    public IReadOnlyList<string> Filters => [ReportFilters.Status];
    public IReadOnlyList<string> StatusOptions => ["Active", "Inactive"];

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var today = ReportPeriods.AsOf(new ReportQuery(), timeProvider);
        var tenants = db.Tenants.AsNoTracking();
        if (query.Status is { Length: > 0 } status)
        {
            var active = status.Equals("Active", StringComparison.OrdinalIgnoreCase);
            tenants = tenants.Where(t => t.IsActive == active);
        }

        var list = await ReportPeriods.TakeCappedAsync(tenants.OrderBy(t => t.DisplayName), cancellationToken);
        var agreementCounts = await db.RentalAgreements.AsNoTracking()
            .Where(a => a.IsActive && a.TerminationDate == null && (a.AgreementEndDate == null || a.AgreementEndDate >= today))
            .GroupBy(a => a.TenantId)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.TenantId, g => g.Count, cancellationToken);

        var rows = list.Take(ReportPeriods.MaxRows).Select(t => new Dictionary<string, object?>
        {
            ["code"] = t.TenantCode,
            ["name"] = t.DisplayName,
            ["legalName"] = t.LegalName,
            ["type"] = t.TenantType.ToString(),
            ["gstin"] = t.GstNumber,
            ["pan"] = t.PanNumber,
            ["registration"] = t.TaxRegistrationStatus.ToString(),
            ["igst"] = t.IsIgstApplicable,
            ["state"] = $"{t.StateCode} {t.State}",
            ["email"] = t.PrimaryEmail,
            ["phone"] = t.PrimaryPhone,
            ["agreements"] = agreementCounts.GetValueOrDefault(t.Id),
            ["migrated"] = t.ExistingTenantBeforeSystem,
            ["status"] = t.IsActive ? "Active" : "Inactive",
        }).ToList();

        return new ReportData(
            string.IsNullOrWhiteSpace(query.Status) ? "All tenants" : $"{query.Status} tenants",
            [
                new("code", "Code"),
                new("name", "Tenant"),
                new("legalName", "Legal name", InPdf: false),
                new("type", "Type", InPdf: false),
                new("gstin", "GSTIN"),
                new("pan", "PAN", InPdf: false),
                new("registration", "GST registration"),
                new("igst", "IGST", InPdf: false),
                new("state", "State", InPdf: false),
                new("email", "Invoice email"),
                new("phone", "Phone"),
                new("agreements", "Active agreements", Number),
                new("migrated", "Existing before system", InPdf: false),
                new("status", "Status", Status),
            ],
            rows,
            list.Count > ReportPeriods.MaxRows);
    }
}

internal sealed class AgreementReport(IApplicationDbContext db, ReportLookups lookups, TimeProvider timeProvider) : IReport
{
    public string Code => "agreements";
    public string Title => "Rental agreements";
    public string Description => "Agreements with unit, term, rent, deposit and current status.";
    public string Category => ReportCategories.Masters;
    public IReadOnlyList<string> Filters => [ReportFilters.Hotel, ReportFilters.Tenant, ReportFilters.Status];
    public IReadOnlyList<string> StatusOptions => ["Current", "Expired", "Terminated", "Inactive"];

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var today = ReportPeriods.AsOf(new ReportQuery(), timeProvider);
        var agreements = db.RentalAgreements.AsNoTracking().Include(a => a.Hotel).Include(a => a.Tenant).AsQueryable();
        if (query.HotelId is { } hotelId)
        {
            agreements = agreements.Where(a => a.HotelId == hotelId);
        }

        if (query.TenantId is { } tenantId)
        {
            agreements = agreements.Where(a => a.TenantId == tenantId);
        }

        var list = await ReportPeriods.TakeCappedAsync(agreements.OrderBy(a => a.Hotel!.DisplayName).ThenBy(a => a.ShopOrUnitNumber), cancellationToken);
        string StatusOf(Domain.Tenants.RentalAgreement a) =>
            a.TerminationDate is not null ? "Terminated"
            : !a.IsActive ? "Inactive"
            : a.AgreementEndDate is { } end && end < today ? "Expired"
            : "Current";

        var rows = list.Take(ReportPeriods.MaxRows)
            .Where(a => string.IsNullOrWhiteSpace(query.Status) || string.Equals(StatusOf(a), query.Status, StringComparison.OrdinalIgnoreCase))
            .Select(a => new Dictionary<string, object?>
            {
                ["agreement"] = a.AgreementNumber,
                ["hotel"] = a.Hotel!.DisplayName,
                ["tenant"] = a.Tenant!.DisplayName,
                ["unit"] = a.ShopOrUnitNumber,
                ["area"] = a.AreaInSquareFeet,
                ["start"] = a.AgreementStartDate,
                ["end"] = a.AgreementEndDate,
                ["billingStart"] = a.BillingStartDate,
                ["rent"] = a.MonthlyRentAmount,
                ["deposit"] = a.SecurityDepositAmount,
                ["autoInvoice"] = a.IsAutoInvoiceEnabled,
                ["status"] = StatusOf(a),
            }).ToList();

        return new ReportData(
            await lookups.ScopeAsync(query, $"As of {today:dd-MMM-yyyy}", cancellationToken),
            [
                new("agreement", "Agreement"),
                new("hotel", "Hotel", InPdf: false),
                new("tenant", "Tenant"),
                new("unit", "Unit"),
                new("area", "Sq. ft.", Number),
                new("start", "Start", Date),
                new("end", "End", Date),
                new("billingStart", "Billing from", Date, InPdf: false),
                new("rent", "Monthly rent", Money, true),
                new("deposit", "Deposit", Money, true),
                new("autoInvoice", "Auto invoice", InPdf: false),
                new("status", "Status", Status),
            ],
            rows,
            list.Count > ReportPeriods.MaxRows);
    }
}

internal sealed class AuditReport(IApplicationDbContext db, TimeProvider timeProvider) : IReport
{
    public string Code => "audit";
    public string Title => "Audit report";
    public string Description => "Who changed what and when, including sign-ins, billing runs, payments and exports.";
    public string Category => ReportCategories.Audit;
    public string? ExtraPermission => Permissions.AuditView;
    public IReadOnlyList<string> Filters => [ReportFilters.DateRange];

    public async Task<ReportData> BuildAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var (from, to) = ReportPeriods.Range(query, timeProvider);
        var (fromUtc, toUtc) = ReportPeriods.UtcBounds(from, to);
        var list = await ReportPeriods.TakeCappedAsync(
            db.AuditLogs.AsNoTracking().Where(a => a.TimestampUtc >= fromUtc && a.TimestampUtc < toUtc).OrderByDescending(a => a.TimestampUtc),
            cancellationToken);
        var rows = list.Take(ReportPeriods.MaxRows).Select(a => new Dictionary<string, object?>
        {
            ["timestamp"] = a.TimestampUtc,
            ["user"] = a.UserName ?? a.Source,
            ["action"] = a.Action,
            ["entityType"] = a.EntityType,
            ["entityId"] = a.EntityId,
            ["reason"] = a.Reason,
            ["source"] = a.Source,
            ["ip"] = a.IpAddress,
        }).ToList();

        return new ReportData(
            ReportPeriods.Describe(from, to),
            [
                new("timestamp", "When", ReportColumnTypes.DateTime),
                new("user", "User"),
                new("action", "Action"),
                new("entityType", "Record type"),
                new("entityId", "Record id", InPdf: false),
                new("reason", "Reason"),
                new("source", "Source", InPdf: false),
                new("ip", "IP address", InPdf: false),
            ],
            rows,
            list.Count > ReportPeriods.MaxRows);
    }
}
