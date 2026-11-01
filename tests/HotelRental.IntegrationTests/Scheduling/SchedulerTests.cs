using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using HotelRental.Application.Scheduling;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Invoices;
using HotelRental.Contracts.Scheduler;
using HotelRental.Domain.Invoices;
using HotelRental.Domain.Scheduling;
using HotelRental.Infrastructure.Persistence;
using HotelRental.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HotelRental.IntegrationTests.Scheduling;

public sealed class SchedulerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly DateTimeOffset FarFuture = new(2099, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [PostgresFact]
    public async Task MissedMonthStart_RunsOnceAsRecovery_WhenTheWorkerComesBackLate()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await BillingScenarios.CreateAsync(client);
        await PauseAllJobsAsync();
        await SetNextRunAsync(JobNames.MonthlyInvoiceGeneration, new DateTimeOffset(2026, 11, 1, 2, 30, 0, TimeSpan.Zero));
        var engine = factory.Services.GetRequiredService<SchedulerEngine>();
        var backOnline = new DateTimeOffset(2026, 11, 3, 4, 0, 0, TimeSpan.Zero);

        (await engine.RunDueJobsAsync(backOnline, CancellationToken.None)).Should().Be(1);
        (await engine.RunDueJobsAsync(backOnline.AddMinutes(1), CancellationToken.None)).Should().Be(0);

        var executions = await ExecutionsAsync(2026, 11);
        executions.Should().ContainSingle().Which.TriggeredBy.Should().Be(TriggerSource.Recovery);
        (await InvoiceCountAsync(scenario.Hotel.Id, 11)).Should().Be(2);
        (await ConfigurationAsync(JobNames.MonthlyInvoiceGeneration)).NextRunAt.Should().Be(new DateTimeOffset(2026, 12, 1, 2, 30, 0, TimeSpan.Zero));
    }

    [PostgresFact]
    public async Task StartupRecovery_BillsAMissedMonthExactlyOnce()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await BillingScenarios.CreateAsync(client);
        var engine = factory.Services.GetRequiredService<SchedulerEngine>();
        var now = new DateTimeOffset(2026, 12, 2, 6, 0, 0, TimeSpan.Zero);
        await PauseAllJobsAsync();

        await SetNextRunAsync(JobNames.SchedulerRecovery, now.AddMinutes(-1));
        await engine.RunDueJobsAsync(now, CancellationToken.None);
        await SetNextRunAsync(JobNames.SchedulerRecovery, now);
        await engine.RunDueJobsAsync(now.AddMinutes(5), CancellationToken.None);

        (await ExecutionsAsync(2026, 12)).Should().ContainSingle().Which.TriggeredBy.Should().Be(TriggerSource.Recovery);
        (await InvoiceCountAsync(scenario.Hotel.Id, 12)).Should().Be(2);
        (await ConfigurationAsync(JobNames.SchedulerRecovery)).LastMessage.Should().Contain("already run");
    }

    [PostgresFact]
    public async Task ConcurrentWorkers_ClaimADueJobOnlyOnce()
    {
        using var client = await factory.CreateAdminClientAsync();
        await BillingScenarios.CreateAsync(client);
        await PauseAllJobsAsync();
        await SetNextRunAsync(JobNames.MonthlyInvoiceGeneration, new DateTimeOffset(2027, 1, 1, 2, 30, 0, TimeSpan.Zero));
        var engine = factory.Services.GetRequiredService<SchedulerEngine>();
        var now = new DateTimeOffset(2027, 1, 1, 2, 31, 0, TimeSpan.Zero);

        var counts = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => engine.RunDueJobsAsync(now, CancellationToken.None)));

        counts.Sum().Should().Be(1);
        (await ExecutionsAsync(2027, 1)).Should().ContainSingle().Which.TriggeredBy.Should().Be(TriggerSource.Scheduler);
    }

    [PostgresFact]
    public async Task OverdueJob_MarksUnpaidInvoicesPastDueDate()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await BillingScenarios.CreateAsync(client);
        await client.PostOkAsync<HotelRental.Contracts.Billing.ExecutionResponse>("/api/v1/scheduler/run",
            new HotelRental.Contracts.Billing.BillingRunRequest { BillingYear = 2026, BillingMonth = 11, HotelId = scenario.Hotel.Id });
        await PauseAllJobsAsync();
        var now = new DateTimeOffset(2026, 11, 15, 0, 0, 0, TimeSpan.Zero);
        await SetNextRunAsync(JobNames.OverdueStatusUpdate, now.AddMinutes(-1));

        await factory.Services.GetRequiredService<SchedulerEngine>().RunDueJobsAsync(now, CancellationToken.None);

        var invoices = await client.GetFromJsonAsync<PagedResult<InvoiceSummaryResponse>>($"/api/v1/invoices?hotelId={scenario.Hotel.Id}");
        invoices!.Items.Should().HaveCount(2).And.OnlyContain(i => i.InvoiceStatus == "Overdue");
    }

    [PostgresFact]
    public async Task StatusEndpoint_ReportsWorkerHealth_AndConfigurationIsValidated()
    {
        using var client = await factory.CreateAdminClientAsync();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<HotelRentalDbContext>().SchedulerHeartbeats.ExecuteDeleteAsync();
        }

        var offline = await client.GetFromJsonAsync<SchedulerStatusResponse>("/api/v1/scheduler/status");
        offline!.WorkerOnline.Should().BeFalse();
        offline.Warnings.Should().Contain(w => w.Contains("scheduler worker"));

        await factory.Services.GetRequiredService<SchedulerEngine>().HeartbeatAsync("test-worker", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, CancellationToken.None);
        (await client.GetFromJsonAsync<SchedulerStatusResponse>("/api/v1/scheduler/status"))!.WorkerOnline.Should().BeTrue();

        var invalid = await client.PutAsJsonAsync($"/api/v1/scheduler/configuration/{JobNames.MonthlyInvoiceGeneration}",
            new SchedulerConfigurationRequest { ScheduleType = "Monthly", TimeOfDay = new TimeOnly(8, 0) });
        invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var updated = await client.PutOkAsync<SchedulerConfigurationResponse>($"/api/v1/scheduler/configuration/{JobNames.MonthlyInvoiceGeneration}",
            new SchedulerConfigurationRequest { ScheduleType = "Monthly", DayOfMonth = 1, TimeOfDay = new TimeOnly(7, 15), TimeZoneId = "Asia/Kolkata" });
        updated.TimeOfDay.Should().Be(new TimeOnly(7, 15));
        updated.NextRunAt.Should().NotBeNull();
        updated.UpdatedBy.Should().Be(ApiFactory.AdminEmail);

        var jobs = await client.GetFromJsonAsync<List<SchedulerConfigurationResponse>>("/api/v1/scheduler/configuration");
        jobs!.Select(j => j.JobName).Should().BeEquivalentTo(
        [
            JobNames.MonthlyInvoiceGeneration, JobNames.InvoiceEmailDispatch, JobNames.ElectricityEntryReminder, JobNames.OverdueStatusUpdate,
            JobNames.FailedEmailRetry, JobNames.SchedulerRecovery, JobNames.TemporaryFileCleanup,
        ]);
    }

    private async Task PauseAllJobsAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HotelRentalDbContext>();
        await db.SchedulerConfigurations
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.NextRunAt, FarFuture).SetProperty(c => c.IsEnabled, true));
        await db.SchedulerConfigurations.Where(c => c.JobName == JobNames.MonthlyInvoiceGeneration)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.DayOfMonth, 1).SetProperty(c => c.TimeOfDay, new TimeOnly(8, 0))
                .SetProperty(c => c.TimeZoneId, "Asia/Kolkata"));
    }

    private async Task SetNextRunAsync(string jobName, DateTimeOffset nextRun)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<HotelRentalDbContext>().SchedulerConfigurations
            .Where(c => c.JobName == jobName)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.NextRunAt, nextRun));
    }

    private async Task<SchedulerConfiguration> ConfigurationAsync(string jobName)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<HotelRentalDbContext>().SchedulerConfigurations.AsNoTracking()
            .SingleAsync(c => c.JobName == jobName);
    }

    private async Task<List<SchedulerExecution>> ExecutionsAsync(int year, int month)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<HotelRentalDbContext>().SchedulerExecutions.AsNoTracking()
            .Where(e => e.JobName == JobNames.MonthlyInvoiceGeneration && e.BillingYear == year && e.BillingMonth == month && e.HotelId == null)
            .ToListAsync();
    }

    private async Task<int> InvoiceCountAsync(Guid hotelId, int month)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<HotelRentalDbContext>().Invoices
            .CountAsync(i => i.HotelId == hotelId && i.BillingMonth == month && i.InvoiceStatus != InvoiceStatus.Cancelled);
    }
}
