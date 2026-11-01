using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using HotelRental.Contracts.Charges;
using HotelRental.Contracts.Electricity;
using HotelRental.Contracts.Settings;
using HotelRental.Contracts.Tenants;
using HotelRental.IntegrationTests.Infrastructure;

namespace HotelRental.IntegrationTests.Electricity;

public sealed class ElectricityTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const int Year = 2026;
    private const int Month = 11;

    [PostgresFact]
    public async Task Workspace_ListsPendingEntries_ThenEntryAndApprovalUpdateTheSummary()
    {
        using var client = await factory.CreateAdminClientAsync();
        var (hotelId, agreement, elecId) = await CreateElectricityAgreementAsync(client);

        var workspace = await GetWorkspaceAsync(client, hotelId);
        workspace.Summary.Should().Be(new ElectricitySummary(1, 0, 1, 0, 0, 0, 0));
        workspace.Rows.Single().Status.Should().Be("Pending");

        var entry = await client.PutOkAsync<ElectricityEntryResponse>("/api/v1/electricity-entries", Entry(agreement.Id, elecId) with
        {
            PreviousMeterReading = 1000, CurrentMeterReading = 1450, RatePerUnit = 9.5m, FixedCharge = 250,
        });
        entry.EntryStatus.Should().Be("Entered");
        entry.UnitsConsumed.Should().Be(450);
        entry.ManualTaxableAmount.Should().Be(4525m);
        entry.EnteredBy.Should().Be(ApiFactory.AdminEmail);

        var approved = await client.PostOkAsync<List<ElectricityEntryResponse>>("/api/v1/electricity-entries/approve",
            new ApproveElectricityRequest([entry.Id]));
        approved.Single().EntryStatus.Should().Be("Approved");

        workspace = await GetWorkspaceAsync(client, hotelId);
        workspace.Summary.Should().Be(new ElectricitySummary(1, 1, 0, 0, 1, 0, 0));
    }

    [PostgresFact]
    public async Task Saving_TheSameMonthTwice_UpdatesTheEntry_AndEditingAnApprovedEntryRequiresReapproval()
    {
        using var client = await factory.CreateAdminClientAsync();
        var (_, agreement, elecId) = await CreateElectricityAgreementAsync(client);
        var first = await client.PutOkAsync<ElectricityEntryResponse>("/api/v1/electricity-entries", Entry(agreement.Id, elecId) with { ManualTaxableAmount = 5000 });
        await client.PostOkAsync<List<ElectricityEntryResponse>>("/api/v1/electricity-entries/approve", new ApproveElectricityRequest([first.Id]));

        var second = await client.PutOkAsync<ElectricityEntryResponse>("/api/v1/electricity-entries", Entry(agreement.Id, elecId) with { ManualTaxableAmount = 5200 });

        second.Id.Should().Be(first.Id, "an agreement has one entry per charge type and month");
        second.ManualTaxableAmount.Should().Be(5200);
        second.EntryStatus.Should().Be("Entered");
        second.ApprovedAt.Should().BeNull();
    }

    [PostgresFact]
    public async Task Entry_BeforeBillingStart_OrWithoutAmount_IsRejected()
    {
        using var client = await factory.CreateAdminClientAsync();
        var (_, agreement, elecId) = await CreateElectricityAgreementAsync(client);

        var early = await client.PutAsJsonAsync("/api/v1/electricity-entries", Entry(agreement.Id, elecId) with
        {
            BillingMonth = 9, ManualTaxableAmount = 100,
        });
        early.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var noAmount = await client.PutAsJsonAsync("/api/v1/electricity-entries", Entry(agreement.Id, elecId) with
        {
            PreviousMeterReading = 1, CurrentMeterReading = 2,
        });
        noAmount.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [PostgresFact]
    public async Task Skip_RecordsReason_AndBulkEntryIsAllOrNothing()
    {
        using var client = await factory.CreateAdminClientAsync();
        var (hotelId, agreement, elecId) = await CreateElectricityAgreementAsync(client);

        var skipped = await client.PostOkAsync<ElectricityEntryResponse>("/api/v1/electricity-entries/skip", new ElectricitySkipRequest
        {
            RentalAgreementId = agreement.Id, ChargeTypeId = elecId, BillingYear = Year, BillingMonth = Month, Reason = "Meter replaced",
        });
        skipped.EntryStatus.Should().Be("Skipped");
        skipped.SkipReason.Should().Be("Meter replaced");

        var bulk = await client.PutAsJsonAsync("/api/v1/electricity-entries/bulk", new BulkElectricityEntryRequest(
        [
            Entry(agreement.Id, elecId) with { BillingMonth = 12, ManualTaxableAmount = 3000 },
            Entry(Guid.NewGuid(), elecId) with { BillingMonth = 12, ManualTaxableAmount = 3000 },
        ]));
        bulk.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await client.GetFromJsonAsync<ElectricityWorkspaceResponse>(
            $"/api/v1/electricity-entries/workspace?hotelId={hotelId}&year={Year}&month=12"))!.Summary.Pending.Should().Be(1);
    }

    [PostgresFact]
    public async Task Settings_ValidateValues_AndDisablingApprovalAutoApprovesEntries()
    {
        using var client = await factory.CreateAdminClientAsync();
        var settings = await client.GetFromJsonAsync<List<SettingResponse>>("/api/v1/settings");
        settings!.Single(s => s.Key == "Billing.MissingElectricityPolicy").Value.Should().Be("SkipElectricityOnly");

        (await client.PutAsJsonAsync("/api/v1/settings/Billing.MissingElectricityPolicy", new UpdateSettingRequest("Invent")))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        await client.PutOkAsync<SettingResponse>("/api/v1/settings/Billing.RequireElectricityApproval", new UpdateSettingRequest("false"));
        try
        {
            var (_, agreement, elecId) = await CreateElectricityAgreementAsync(client);
            var entry = await client.PutOkAsync<ElectricityEntryResponse>("/api/v1/electricity-entries", Entry(agreement.Id, elecId) with { ManualTaxableAmount = 800 });
            entry.EntryStatus.Should().Be("Approved");
        }
        finally
        {
            await client.PutOkAsync<SettingResponse>("/api/v1/settings/Billing.RequireElectricityApproval", new UpdateSettingRequest("true"));
        }
    }

    private static ElectricityEntryRequest Entry(Guid agreementId, Guid chargeTypeId) => new()
    {
        RentalAgreementId = agreementId,
        ChargeTypeId = chargeTypeId,
        BillingYear = Year,
        BillingMonth = Month,
    };

    private static async Task<ElectricityWorkspaceResponse> GetWorkspaceAsync(HttpClient client, Guid hotelId) =>
        (await client.GetFromJsonAsync<ElectricityWorkspaceResponse>(
            $"/api/v1/electricity-entries/workspace?hotelId={hotelId}&year={Year}&month={Month}"))!;

    private static async Task<(Guid HotelId, RentalAgreementResponse Agreement, Guid ElecId)> CreateElectricityAgreementAsync(HttpClient client)
    {
        var elec = (await client.GetFromJsonAsync<List<ChargeTypeResponse>>("/api/v1/charge-types"))!.Single(t => t.Code == "ELEC");
        var hotel = await client.CreateHotelAsync();
        var tenant = await client.CreateTenantAsync();
        var agreement = await client.CreateAgreementAsync(TestData.Agreement(hotel.Id, tenant.Id, "EL-1"));
        await client.PostCreatedAsync<ChargeConfigurationResponse>("/api/v1/tenant-charge-configurations", new ChargeConfigurationRequest
        {
            RentalAgreementId = agreement.Id,
            ChargeTypeId = elec.Id,
            CgstRate = 9,
            SgstRate = 9,
            IgstRate = 18,
            EffectiveFrom = agreement.AgreementStartDate,
        });
        return (hotel.Id, agreement, elec.Id);
    }
}
