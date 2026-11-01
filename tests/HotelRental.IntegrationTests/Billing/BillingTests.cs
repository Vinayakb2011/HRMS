using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using HotelRental.Application.Abstractions;
using HotelRental.Contracts.Billing;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Electricity;
using HotelRental.Contracts.Invoices;
using HotelRental.Contracts.Settings;
using HotelRental.Domain.Billing;
using HotelRental.Infrastructure.Persistence;
using HotelRental.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static HotelRental.IntegrationTests.Infrastructure.BillingScenarios;

namespace HotelRental.IntegrationTests.Billing;

public sealed class BillingTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [PostgresFact]
    public async Task MonthlyRun_GeneratesSeparateInvoices_WithCorrectTaxAndNumbers()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);

        var execution = await RunAsync(client, scenario);

        execution.Status.Should().Be("Completed");
        execution.TotalInvoices.Should().Be(2);
        var invoices = await InvoicesAsync(client, scenario);
        var rent = invoices.Single(i => i.InvoiceCategory == "MonthlyRental");
        rent.InvoiceNumber.Should().Be("RENT/2026-27/000001");
        rent.TaxableAmount.Should().Be(75000m);
        rent.TaxAmount.Should().Be(13500m);
        rent.TotalAmount.Should().Be(88500m);
        rent.InvoiceDate.Should().Be(new DateOnly(Year, Month, 1));
        rent.DueDate.Should().Be(new DateOnly(Year, Month, 10));

        var maintenance = await client.GetFromJsonAsync<InvoiceDetailResponse>($"/api/v1/invoices/{invoices.Single(i => i.InvoiceCategory == "MaintenanceCharges").Id}");
        maintenance!.Summary.InvoiceNumber.Should().Be("MAINT/2026-27/000001");
        maintenance.Lines.Single().Should().Match<InvoiceLineResponse>(l => l.Quantity == 450 && l.Rate == 12.5m && l.TaxableAmount == 5625m &&
                                                                            l.CgstAmount == 506.25m && l.SgstAmount == 506.25m && l.IgstAmount == 0);
        maintenance.RoundingAdjustment.Should().Be(0.50m);
        maintenance.Summary.TotalAmount.Should().Be(6638m);
        maintenance.AmountInWords.Should().Be("Indian Rupees Six Thousand Six Hundred Thirty-Eight Only");
    }

    [PostgresFact]
    public async Task InterStateTenant_IsChargedIgstOnly()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client, interState: true);

        await RunAsync(client, scenario);

        var rent = (await InvoicesAsync(client, scenario)).Single(i => i.InvoiceCategory == "MonthlyRental");
        var detail = await client.GetFromJsonAsync<InvoiceDetailResponse>($"/api/v1/invoices/{rent.Id}");
        detail!.IgstAmount.Should().Be(13500m);
        detail.CgstAmount.Should().Be(0);
        detail.SgstAmount.Should().Be(0);
        detail.Summary.TaxMode.Should().Be("InterState");
    }

    [PostgresFact]
    public async Task Rerun_IsIdempotent_AndNeverCreatesDuplicates()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);
        await RunAsync(client, scenario);

        var second = await RunAsync(client, scenario);

        second.TotalInvoices.Should().Be(0);
        second.Items!.Should().OnlyContain(i => i.Status == "AlreadyInvoiced");
        (await InvoicesAsync(client, scenario)).Should().HaveCount(2);
    }

    [PostgresFact]
    public async Task DatabaseRejectsASecondLiveInvoiceForTheSameUnitAndMonth()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);
        await RunAsync(client, scenario);
        var rentId = (await InvoicesAsync(client, scenario)).Single(i => i.InvoiceCategory == "MonthlyRental").Id;

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HotelRentalDbContext>();
        var copy = await db.Invoices.AsNoTracking().Include(i => i.Lines).FirstAsync(i => i.Id == rentId);
        copy.Id = Guid.CreateVersion7();
        copy.InvoiceNumber = "RENT/2026-27/DUPLICATE";
        copy.Lines = [];
        db.Invoices.Add(copy);

        var save = () => db.SaveChangesAsync();
        (await save.Should().ThrowAsync<DbUpdateException>()).Which.InnerException.Should().BeOfType<Npgsql.PostgresException>()
            .Which.ConstraintName.Should().Be("ux_invoices_billing_unit_month");
    }

    [PostgresFact]
    public async Task InvoiceNumbers_AreUniqueAndGapFree_UnderConcurrency()
    {
        using var client = await factory.CreateAdminClientAsync();
        var hotel = await client.CreateHotelAsync();

        var numbers = await Task.WhenAll(Enumerable.Range(0, 25).Select(async _ =>
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HotelRentalDbContext>();
            var allocator = scope.ServiceProvider.GetRequiredService<IInvoiceNumberAllocator>();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var number = await allocator.AllocateAsync(hotel.Id, InvoiceCategory.TowerRental, "2026-27", CancellationToken.None);
            await transaction.CommitAsync();
            return number;
        }));

        numbers.Should().OnlyHaveUniqueItems();
        numbers.Select(n => int.Parse(n.Split('/')[^1])).Order().Should().Equal(Enumerable.Range(1, 25));
    }

    [PostgresFact]
    public async Task MissingElectricity_SkipsOnlyElectricity_ThenGeneratesItOnceApproved()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client, withElectricity: true);

        var first = await RunAsync(client, scenario);

        first.Status.Should().Be("PartiallyCompleted");
        first.TotalInvoices.Should().Be(2);
        var skipped = first.Items!.Single(i => i.ChargeDescription == "Electricity Charges");
        skipped.Status.Should().Be("Skipped");
        skipped.Message.Should().Contain("not entered");
        first.ErrorSummary.Should().Contain("Electricity Charges");

        var entry = await client.PutOkAsync<ElectricityEntryResponse>("/api/v1/electricity-entries", new ElectricityEntryRequest
        {
            RentalAgreementId = scenario.Agreement.Id, ChargeTypeId = scenario.ChargeTypes["ELEC"].Id, BillingYear = Year, BillingMonth = Month,
            PreviousMeterReading = 2000, CurrentMeterReading = 2300, RatePerUnit = 10, FixedCharge = 500,
        });
        await client.PostOkAsync<List<ElectricityEntryResponse>>("/api/v1/electricity-entries/approve", new ApproveElectricityRequest([entry.Id]));

        var second = await RunAsync(client, scenario);

        second.TotalInvoices.Should().Be(1);
        second.Status.Should().Be("Completed");
        var elec = (await InvoicesAsync(client, scenario)).Single(i => i.InvoiceCategory == "ElectricityCharges");
        elec.TaxableAmount.Should().Be(3500m);
        (await client.GetFromJsonAsync<ElectricityEntryResponse>($"/api/v1/electricity-entries/{entry.Id}"))!.EntryStatus.Should().Be("IncludedInInvoice");
    }

    [PostgresFact]
    public async Task HoldTenantPolicy_HoldsEveryInvoiceForTheTenant()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client, withElectricity: true);
        await client.PutOkAsync<SettingResponse>("/api/v1/settings/Billing.MissingElectricityPolicy", new UpdateSettingRequest("HoldTenant"));
        try
        {
            var execution = await RunAsync(client, scenario);

            execution.TotalInvoices.Should().Be(0);
            execution.Items!.Should().HaveCount(3).And.OnlyContain(i => i.Status == "Held");
            (await InvoicesAsync(client, scenario)).Should().BeEmpty();
        }
        finally
        {
            await client.PutOkAsync<SettingResponse>("/api/v1/settings/Billing.MissingElectricityPolicy", new UpdateSettingRequest("SkipElectricityOnly"));
        }
    }

    [PostgresFact]
    public async Task DisabledTenant_AndMonthsBeforeBillingStart_AreNotBilled()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);

        var beforeStart = await RunAsync(client, scenario, month: 10);
        beforeStart.TotalInvoices.Should().Be(0);
        beforeStart.Items.Should().BeEmpty("billing starts in November; earlier months are never billed retroactively");

        await client.PostOkAsync<HotelRental.Contracts.Tenants.TenantResponse>($"/api/v1/tenants/{scenario.Tenant.Id}/disable");
        var disabled = await RunAsync(client, scenario);
        disabled.TotalInvoices.Should().Be(0);
        disabled.Items.Should().BeEmpty();
    }

    [PostgresFact]
    public async Task IssuedInvoice_KeepsItsSnapshot_WhenMasterDataChanges()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);
        await RunAsync(client, scenario);
        var rentId = (await InvoicesAsync(client, scenario)).Single(i => i.InvoiceCategory == "MonthlyRental").Id;
        var before = (await client.GetFromJsonAsync<InvoiceDetailResponse>($"/api/v1/invoices/{rentId}"))!;

        var tenant = await client.GetFromJsonAsync<HotelRental.Contracts.Tenants.TenantResponse>($"/api/v1/tenants/{scenario.Tenant.Id}");
        await client.PutOkAsync<HotelRental.Contracts.Tenants.TenantResponse>($"/api/v1/tenants/{scenario.Tenant.Id}", TestData.Tenant(stateCode: "29", igst: true) with
        {
            TenantCode = tenant!.TenantCode, DisplayName = "Renamed Tenant", RowVersion = tenant.RowVersion,
        });
        var accounts = await client.GetFromJsonAsync<List<HotelRental.Contracts.Hotels.BankAccountResponse>>($"/api/v1/hotels/{scenario.Hotel.Id}/bank-accounts");
        await client.PutOkAsync<HotelRental.Contracts.Hotels.BankAccountResponse>($"/api/v1/hotels/{scenario.Hotel.Id}/bank-accounts/{accounts![0].Id}",
            TestData.BankAccount(isDefault: true) with { AccountNumber = "999999999999", RowVersion = accounts[0].RowVersion });

        var after = (await client.GetFromJsonAsync<InvoiceDetailResponse>($"/api/v1/invoices/{rentId}"))!;
        after.SnapshotJson.Should().Be(before.SnapshotJson);
        after.SnapshotJson.Should().Contain("Sunrise Retail").And.Contain("123456789012").And.Contain("27AAPFU0939F1ZV");
        after.TenantGstNumber.Should().Be("27AAPFU0939F1ZV");
        after.CgstAmount.Should().Be(6750m);
    }

    [PostgresFact]
    public async Task Cancel_KeepsTheNumber_AndRegeneratedInvoiceGetsTheNextNumber()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);
        await RunAsync(client, scenario);
        var rent = (await InvoicesAsync(client, scenario)).Single(i => i.InvoiceCategory == "MonthlyRental");

        var cancelled = await client.PostOkAsync<InvoiceDetailResponse>($"/api/v1/invoices/{rent.Id}/cancel", new CancelInvoiceRequest("Wrong rent amount"));
        cancelled.Summary.InvoiceStatus.Should().Be("Cancelled");
        cancelled.Summary.InvoiceNumber.Should().Be("RENT/2026-27/000001");

        await RunAsync(client, scenario);
        var live = (await InvoicesAsync(client, scenario)).Where(i => i.InvoiceCategory == "MonthlyRental" && i.InvoiceStatus != "Cancelled");
        live.Single().InvoiceNumber.Should().Be("RENT/2026-27/000002");
    }

    [PostgresFact]
    public async Task Replace_MarksOriginalReplaced_AndLinksTheNewInvoice()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);
        await RunAsync(client, scenario);
        var maintenance = (await InvoicesAsync(client, scenario)).Single(i => i.InvoiceCategory == "MaintenanceCharges");

        var replacement = await client.PostOkAsync<InvoiceDetailResponse>($"/api/v1/invoices/{maintenance.Id}/replace",
            new CancelInvoiceRequest("Area corrected"));

        replacement.ReplacesInvoiceId.Should().Be(maintenance.Id);
        replacement.Summary.InvoiceNumber.Should().Be("MAINT/2026-27/000002");
        var original = await client.GetFromJsonAsync<InvoiceDetailResponse>($"/api/v1/invoices/{maintenance.Id}");
        original!.Summary.InvoiceStatus.Should().Be("Replaced");
        original.ReplacedByInvoiceId.Should().Be(replacement.Summary.Id);
    }

    [PostgresFact]
    public async Task Payments_AndCreditNotes_UpdateBalances()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);
        await RunAsync(client, scenario);
        var rent = (await InvoicesAsync(client, scenario)).Single(i => i.InvoiceCategory == "MonthlyRental");

        var partial = await client.PostOkAsync<InvoiceDetailResponse>($"/api/v1/invoices/{rent.Id}/payments", new RecordPaymentRequest
        {
            PaymentDate = new DateOnly(Year, Month, 8), Amount = 50000, PaymentMode = "Upi", Reference = "UTR123",
        });
        partial.Summary.InvoiceStatus.Should().Be("PartiallyPaid");
        partial.Summary.BalanceAmount.Should().Be(38500m);

        var overpay = await client.PostAsJsonAsync($"/api/v1/invoices/{rent.Id}/payments", new RecordPaymentRequest
        {
            PaymentDate = new DateOnly(Year, Month, 9), Amount = 40000,
        });
        overpay.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var note = await client.PostCreatedAsync<InvoiceDetailResponse>($"/api/v1/invoices/{rent.Id}/notes", new CreateNoteRequest
        {
            Category = "CreditNote",
            Reason = "Rent waiver for 2 days",
            Lines = [new NoteLineRequest { Description = "Rent waiver", TaxableAmount = 5000, GstRate = 18 }],
        });
        note.Summary.InvoiceNumber.Should().Be("CN/2026-27/000001");
        note.Summary.TotalAmount.Should().Be(5900m);
        note.CgstAmount.Should().Be(450m);

        var original = await client.GetFromJsonAsync<InvoiceDetailResponse>($"/api/v1/invoices/{rent.Id}");
        original!.Summary.BalanceAmount.Should().Be(32600m);
        original.RelatedNotes.Should().ContainSingle(n => n.Id == note.Summary.Id);
        (await client.PostAsJsonAsync($"/api/v1/invoices/{rent.Id}/cancel", new CancelInvoiceRequest("x")))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, "paid invoices are corrected with notes, not cancelled");
    }

    [PostgresFact]
    public async Task Preview_MatchesTheGeneratedTotals_AndRunIsAudited()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);

        var preview = await client.PostOkAsync<BillingPreviewResponse>("/api/v1/scheduler/run/preview", Request(scenario));
        var execution = await RunAsync(client, scenario);

        preview.ReadyCount.Should().Be(2);
        preview.TotalAmount.Should().Be((await InvoicesAsync(client, scenario)).Sum(i => i.TotalAmount));
        var audit = await client.GetFromJsonAsync<PagedResult<HotelRental.Contracts.Audit.AuditLogResponse>>(
            $"/api/v1/audit-logs?entityType=SchedulerExecution&entityId={execution.Id}");
        audit!.Items.Should().ContainSingle(a => a.Action == "ManualSchedulerExecution");
    }

    private static BillingRunRequest Request(BillingScenario scenario, int month = Month) =>
        new() { BillingYear = Year, BillingMonth = month, HotelId = scenario.Hotel.Id };

    private static Task<ExecutionResponse> RunAsync(HttpClient client, BillingScenario scenario, int month = Month) =>
        client.PostOkAsync<ExecutionResponse>("/api/v1/scheduler/run", Request(scenario, month));

    private static async Task<List<InvoiceSummaryResponse>> InvoicesAsync(HttpClient client, BillingScenario scenario) =>
        (await client.GetFromJsonAsync<PagedResult<InvoiceSummaryResponse>>($"/api/v1/invoices?hotelId={scenario.Hotel.Id}&pageSize=100"))!
        .Items.ToList();
}
