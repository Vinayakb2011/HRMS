using System.Globalization;
using System.Net;
using System.Text;
using HotelRental.Application.Abstractions;
using HotelRental.Application.Billing;
using HotelRental.Application.Common;
using HotelRental.Application.Electricity;
using HotelRental.Application.Settings;
using HotelRental.Contracts.Billing;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Common;
using HotelRental.Domain.Invoices;
using HotelRental.Domain.Scheduling;
using HotelRental.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelRental.Application.Scheduling;

public sealed record JobContext(string JobName, DateTimeOffset NowUtc, DateTimeOffset? ScheduledFireTime, bool IsLate, SchedulerConfiguration Configuration);

public sealed record JobResult(string Status, string? Message, int ItemsProcessed = 0, Guid? ExecutionId = null)
{
    public static JobResult Idle(string? message = null) => new("Completed", message);
}

public interface IScheduledJob
{
    string JobName { get; }

    Task<JobResult> ExecuteAsync(JobContext context, CancellationToken cancellationToken);
}

internal sealed class MonthlyInvoiceGenerationJob(IBillingService billing) : IScheduledJob
{
    public string JobName => JobNames.MonthlyInvoiceGeneration;

    public async Task<JobResult> ExecuteAsync(JobContext context, CancellationToken cancellationToken)
    {
        var fireTime = context.ScheduledFireTime ?? context.NowUtc;
        var local = TimeZoneInfo.ConvertTime(fireTime, HotelClock.Find(context.Configuration.TimeZoneId));
        try
        {
            var execution = await billing.RunAsync(new BillingRunRequest { BillingYear = local.Year, BillingMonth = local.Month },
                context.IsLate ? TriggerSource.Recovery : TriggerSource.Scheduler, fireTime, cancellationToken);
            return new JobResult(execution.Status, $"{execution.TotalInvoices} invoice(s) generated for {local:MMMM yyyy}.",
                execution.TotalInvoices, execution.Id);
        }
        catch (ConflictException exception)
        {
            return new JobResult("Skipped", exception.Message);
        }
    }
}

/// <summary>Detects month-start billing that never ran (machine off, crash) and runs it exactly once.</summary>
internal sealed class SchedulerRecoveryJob(IApplicationDbContext db, IBillingService billing) : IScheduledJob
{
    public string JobName => JobNames.SchedulerRecovery;

    public async Task<JobResult> ExecuteAsync(JobContext context, CancellationToken cancellationToken)
    {
        var monthly = await db.SchedulerConfigurations.AsNoTracking()
            .FirstOrDefaultAsync(c => c.JobName == JobNames.MonthlyInvoiceGeneration, cancellationToken);
        if (monthly is not { IsEnabled: true } || monthly.PreviousOccurrence(context.NowUtc) is not { } dueAt)
        {
            return JobResult.Idle("Monthly billing is disabled or has no past occurrence.");
        }

        var local = TimeZoneInfo.ConvertTime(dueAt, HotelClock.Find(monthly.TimeZoneId));
        var ran = await db.SchedulerExecutions.AsNoTracking().AnyAsync(e =>
            e.JobName == JobNames.MonthlyInvoiceGeneration && e.BillingYear == local.Year && e.BillingMonth == local.Month &&
            e.HotelId == null && (e.Status == ExecutionStatus.Completed || e.Status == ExecutionStatus.PartiallyCompleted ||
                                  e.Status == ExecutionStatus.Running), cancellationToken);
        if (ran)
        {
            return JobResult.Idle($"Billing for {local:MMMM yyyy} has already run.");
        }

        try
        {
            var execution = await billing.RunAsync(new BillingRunRequest { BillingYear = local.Year, BillingMonth = local.Month },
                TriggerSource.Recovery, dueAt, cancellationToken);
            return new JobResult(execution.Status,
                $"Recovered missed billing for {local:MMMM yyyy}: {execution.TotalInvoices} invoice(s) generated.", execution.TotalInvoices, execution.Id);
        }
        catch (ConflictException exception)
        {
            return new JobResult("Skipped", exception.Message);
        }
    }
}

internal sealed class OverdueStatusUpdateJob(IApplicationDbContext db) : IScheduledJob
{
    private static readonly InvoiceStatus[] OpenStatuses =
        [InvoiceStatus.Generated, InvoiceStatus.Approved, InvoiceStatus.QueuedForEmail, InvoiceStatus.Sent, InvoiceStatus.PartiallyPaid];

    public string JobName => JobNames.OverdueStatusUpdate;

    public async Task<JobResult> ExecuteAsync(JobContext context, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(context.NowUtc, HotelClock.Find(context.Configuration.TimeZoneId)).DateTime);
        var overdue = await db.Invoices
            .Where(i => i.DueDate < today && i.BalanceAmount > 0 && OpenStatuses.Contains(i.InvoiceStatus) &&
                        i.InvoiceCategory != InvoiceCategory.CreditNote)
            .ToListAsync(cancellationToken);
        overdue.ForEach(i => i.InvoiceStatus = InvoiceStatus.Overdue);
        await db.SaveChangesAsync(cancellationToken);
        return new JobResult("Completed", $"{overdue.Count} invoice(s) marked overdue.", overdue.Count);
    }
}

internal sealed class ElectricityEntryReminderJob(
    IApplicationDbContext db,
    IElectricityService electricity,
    ISettingsService settings,
    IEnumerable<IAdminNotifier> notifiers,
    ILogger<ElectricityEntryReminderJob> logger) : IScheduledJob
{
    public string JobName => JobNames.ElectricityEntryReminder;

    public async Task<JobResult> ExecuteAsync(JobContext context, CancellationToken cancellationToken)
    {
        var local = TimeZoneInfo.ConvertTime(context.NowUtc, HotelClock.Find(context.Configuration.TimeZoneId));
        var target = new DateOnly(local.Year, local.Month, 1).AddMonths(1);
        var configured = (await settings.GetAsync(SettingKeys.ElectricityReminderEmails, cancellationToken))
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var hotels = await db.Hotels.AsNoTracking().Where(h => h.IsActive).ToListAsync(cancellationToken);
        var reminders = 0;

        foreach (var hotel in hotels)
        {
            var workspace = await electricity.GetWorkspaceAsync(hotel.Id, target.Year, target.Month, cancellationToken);
            var outstanding = workspace.Rows.Where(r => r.ConfigurationIssue is null && r.Status is "Pending" or "Entered").ToList();
            if (outstanding.Count == 0)
            {
                continue;
            }

            var monthName = target.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
            var subject = $"Action needed: {outstanding.Count} electricity entr{(outstanding.Count == 1 ? "y" : "ies")} for {monthName} - {hotel.DisplayName}";
            var text = new StringBuilder($"The following electricity entries for {monthName} must be entered and approved before the monthly billing run:\n\n");
            var html = new StringBuilder($"<p>The following electricity entries for <strong>{WebUtility.HtmlEncode(monthName)}</strong> must be entered and approved before the monthly billing run:</p><ul>");
            foreach (var row in outstanding)
            {
                text.AppendLine($"- {row.TenantName} ({row.AgreementNumber}, unit {row.ShopOrUnitNumber}): {row.Status}");
                html.Append($"<li>{WebUtility.HtmlEncode(row.TenantName)} ({WebUtility.HtmlEncode(row.AgreementNumber)}, unit {WebUtility.HtmlEncode(row.ShopOrUnitNumber)}): {WebUtility.HtmlEncode(row.Status)}</li>");
            }

            html.Append("</ul><p>Missing entries are handled by the configured missing-electricity policy.</p>");
            var recipients = configured.Length > 0 ? configured : [hotel.EmailAddress];
            foreach (var notifier in notifiers)
            {
                await notifier.NotifyAsync(recipients, subject, html.ToString(), text.ToString(), hotel.Id, cancellationToken);
            }

            logger.LogInformation("Electricity reminder for {Hotel}: {Count} entries outstanding", hotel.DisplayName, outstanding.Count);
            reminders++;
        }

        return new JobResult("Completed", reminders == 0 ? "All electricity entries are complete." : $"{reminders} reminder(s) sent.", reminders);
    }
}

internal sealed class TemporaryFileCleanupJob(IDocumentStorage storage) : IScheduledJob
{
    public string JobName => JobNames.TemporaryFileCleanup;

    public Task<JobResult> ExecuteAsync(JobContext context, CancellationToken cancellationToken)
    {
        var removed = storage.CleanTemporaryFiles(context.NowUtc.AddDays(-1));
        return Task.FromResult(new JobResult("Completed", $"{removed} temporary file(s) removed.", removed));
    }
}
