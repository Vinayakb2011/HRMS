using HotelRental.Domain.Billing;
using HotelRental.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Infrastructure.Persistence.Seeding;

/// <summary>Idempotent reference data; existing rows are never overwritten so administrator edits survive upgrades.</summary>
internal sealed class DefaultDataSeeder(HotelRentalDbContext db) : IDataSeeder
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        await SeedChargeTypesAsync(cancellationToken);
        await SeedSchedulerConfigurationsAsync(cancellationToken);
        var templateCodes = await db.EmailTemplates.Select(t => t.Code).ToListAsync(cancellationToken);
        db.EmailTemplates.AddRange(HotelRental.Application.Email.DefaultEmailTemplates.All.Where(t => !templateCodes.Contains(t.Code)));
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedSchedulerConfigurationsAsync(CancellationToken cancellationToken)
    {
        SchedulerConfiguration[] defaults =
        [
            new()
            {
                JobName = JobNames.MonthlyInvoiceGeneration, DisplayName = "Monthly invoice generation",
                Description = "Generates invoices for active agreements on the first day of each month.",
                ScheduleType = ScheduleType.Monthly, DayOfMonth = 1, TimeOfDay = new TimeOnly(8, 0),
            },
            new()
            {
                JobName = JobNames.ElectricityEntryReminder, DisplayName = "Electricity entry reminder",
                Description = "Emails a reminder on the last day of the month about missing electricity entries.",
                ScheduleType = ScheduleType.LastDayOfMonth, TimeOfDay = new TimeOnly(10, 0),
            },
            new()
            {
                JobName = JobNames.InvoiceEmailDispatch, DisplayName = "Invoice email dispatch",
                Description = "Sends queued invoice emails from the outbox.", ScheduleType = ScheduleType.Interval, IntervalMinutes = 2,
            },
            new()
            {
                JobName = JobNames.FailedEmailRetry, DisplayName = "Failed email retry",
                Description = "Releases stuck email deliveries and schedules bounded retries.", ScheduleType = ScheduleType.Interval,
                IntervalMinutes = 15,
            },
            new()
            {
                JobName = JobNames.OverdueStatusUpdate, DisplayName = "Overdue status update",
                Description = "Marks unpaid invoices past their due date as overdue.", ScheduleType = ScheduleType.Daily,
                TimeOfDay = new TimeOnly(0, 30),
            },
            new()
            {
                JobName = JobNames.SchedulerRecovery, DisplayName = "Scheduler recovery",
                Description = "Detects and runs missed month-start billing once. Also runs whenever the worker starts.",
                ScheduleType = ScheduleType.Interval, IntervalMinutes = 60,
            },
            new()
            {
                JobName = JobNames.TemporaryFileCleanup, DisplayName = "Temporary file cleanup",
                Description = "Deletes temporary export and import files older than one day.", ScheduleType = ScheduleType.Daily,
                TimeOfDay = new TimeOnly(2, 0),
            },
        ];

        var existing = await db.SchedulerConfigurations.Select(c => c.JobName).ToListAsync(cancellationToken);
        db.SchedulerConfigurations.AddRange(defaults.Where(c => !existing.Contains(c.JobName)));
    }

    private async Task SeedChargeTypesAsync(CancellationToken cancellationToken)
    {
        ChargeType[] defaults =
        [
            new()
            {
                Code = "RENT", Name = "Monthly Rental", CalculationMethod = CalculationMethod.FixedMonthlyAmount,
                InvoiceCategory = InvoiceCategory.MonthlyRental, SacCode = "997212", DisplayOrder = 1, IsSystem = true,
            },
            new()
            {
                Code = "MAINT", Name = "Maintenance Charges", CalculationMethod = CalculationMethod.AreaBased,
                InvoiceCategory = InvoiceCategory.MaintenanceCharges, DisplayOrder = 2, IsSystem = true,
            },
            new()
            {
                Code = "WATER", Name = "Water Charges", CalculationMethod = CalculationMethod.FixedMonthlyAmount,
                InvoiceCategory = InvoiceCategory.WaterCharges, DisplayOrder = 3, IsSystem = true,
            },
            new()
            {
                Code = "TOWER", Name = "Tower Rental", CalculationMethod = CalculationMethod.FixedMonthlyAmount,
                InvoiceCategory = InvoiceCategory.TowerRental, DisplayOrder = 4, IsSystem = true,
            },
            new()
            {
                Code = "ELEC", Name = "Electricity Charges", CalculationMethod = CalculationMethod.ManualMonthlyAmount,
                InvoiceCategory = InvoiceCategory.ElectricityCharges, RequiresMonthlyManualEntry = true, DisplayOrder = 5, IsSystem = true,
            },
        ];

        var existing = await db.ChargeTypes.IgnoreQueryFilters().Select(t => t.Code).ToListAsync(cancellationToken);
        db.ChargeTypes.AddRange(defaults.Where(type => !existing.Contains(type.Code)));
    }
}
