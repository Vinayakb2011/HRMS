using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Tenants;
using HotelRental.IntegrationTests.Infrastructure;

namespace HotelRental.IntegrationTests.Tenants;

public sealed class TenantAndAgreementTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [PostgresFact]
    public async Task Tenant_GstinMustMatchStateCode_AndCcListIsNormalized()
    {
        using var client = await factory.CreateAdminClientAsync();

        var mismatch = await client.PostAsJsonAsync("/api/v1/tenants", TestData.Tenant() with { StateCode = "29" });
        mismatch.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var unregistered = TestData.Tenant() with { TaxRegistrationStatus = "Unregistered", GstNumber = null, CcEmailAddresses = "a@x.example , b@x.example" };
        var tenant = await client.CreateTenantAsync(unregistered);
        tenant.CcEmailAddresses.Should().Be("a@x.example; b@x.example");

        var registeredWithoutGst = await client.PostAsJsonAsync("/api/v1/tenants", TestData.Tenant() with { GstNumber = null });
        registeredWithoutGst.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [PostgresFact]
    public async Task Agreement_ReportsTaxModeWarning_WhenIgstFlagDisagreesWithStates()
    {
        using var client = await factory.CreateAdminClientAsync();
        var hotel = await client.CreateHotelAsync();
        var interStateWithoutIgst = await client.CreateTenantAsync(TestData.Tenant(stateCode: "29", igst: false));
        var interStateWithIgst = await client.CreateTenantAsync(TestData.Tenant(stateCode: "29", igst: true));

        var flagged = await client.CreateAgreementAsync(TestData.Agreement(hotel.Id, interStateWithoutIgst.Id, "W-1"));
        var consistent = await client.CreateAgreementAsync(TestData.Agreement(hotel.Id, interStateWithIgst.Id, "W-2"));

        flagged.TaxModeWarning.Should().Contain("different states");
        consistent.TaxModeWarning.Should().BeNull();
    }

    [PostgresFact]
    public async Task OverlappingExclusiveAgreement_IsRejected_UnlessAdministratorOverridesWithReason()
    {
        using var client = await factory.CreateAdminClientAsync();
        var hotel = await client.CreateHotelAsync();
        var first = await client.CreateTenantAsync();
        var second = await client.CreateTenantAsync();
        await client.CreateAgreementAsync(TestData.Agreement(hotel.Id, first.Id, "G-10"));

        var overlap = await client.PostAsJsonAsync("/api/v1/rental-agreements", TestData.Agreement(hotel.Id, second.Id, "g-10"));
        overlap.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var noReason = await client.PostAsJsonAsync("/api/v1/rental-agreements",
            TestData.Agreement(hotel.Id, second.Id, "G-10") with { OverrideOverlap = true });
        noReason.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var overridden = await client.CreateAgreementAsync(TestData.Agreement(hotel.Id, second.Id, "G-10") with
        {
            OverrideOverlap = true,
            OverlapOverrideReason = "Shared kiosk approved by management",
        });
        overridden.OverlapOverrideReason.Should().Be("Shared kiosk approved by management");

        var afterExpiry = TestData.Agreement(hotel.Id, second.Id, "G-10") with
        {
            AgreementStartDate = new DateOnly(2027, 4, 1),
            AgreementEndDate = new DateOnly(2028, 3, 31),
            BillingStartDate = new DateOnly(2027, 4, 1),
        };
        (await client.PostAsJsonAsync("/api/v1/rental-agreements", afterExpiry)).StatusCode.Should().Be(HttpStatusCode.Created,
            "an agreement starting after the existing agreements end does not overlap");
    }

    [PostgresFact]
    public async Task Agreement_BillingStartMustNotPrecedeAgreementStart()
    {
        using var client = await factory.CreateAdminClientAsync();
        var hotel = await client.CreateHotelAsync();
        var tenant = await client.CreateTenantAsync();

        var response = await client.PostAsJsonAsync("/api/v1/rental-agreements",
            TestData.Agreement(hotel.Id, tenant.Id) with { BillingStartDate = new DateOnly(2024, 3, 1) });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [PostgresFact]
    public async Task Terminate_ThenRenew_CreatesLinkedAgreement()
    {
        using var client = await factory.CreateAdminClientAsync();
        var hotel = await client.CreateHotelAsync();
        var tenant = await client.CreateTenantAsync();
        var agreement = await client.CreateAgreementAsync(TestData.Agreement(hotel.Id, tenant.Id, "R-1"));

        var renewal = await client.PostCreatedAsync<RentalAgreementResponse>($"/api/v1/rental-agreements/{agreement.Id}/renew",
            new RenewAgreementRequest
            {
                AgreementNumber = $"AG-R-{Guid.NewGuid():N}"[..14],
                AgreementStartDate = new DateOnly(2027, 4, 1),
                AgreementEndDate = new DateOnly(2030, 3, 31),
                MonthlyRentAmount = 82500,
            });
        renewal.RenewedFromAgreementId.Should().Be(agreement.Id);
        renewal.BillingStartDate.Should().Be(new DateOnly(2027, 4, 1));
        (await client.GetFromJsonAsync<RentalAgreementResponse>($"/api/v1/rental-agreements/{agreement.Id}"))!
            .AgreementEndDate.Should().Be(new DateOnly(2027, 3, 31));

        var terminated = await client.PostOkAsync<RentalAgreementResponse>($"/api/v1/rental-agreements/{renewal.Id}/terminate",
            new TerminateAgreementRequest(new DateOnly(2028, 6, 30), "Tenant relocating"));
        terminated.TerminationDate.Should().Be(new DateOnly(2028, 6, 30));

        var again = await client.PostAsJsonAsync($"/api/v1/rental-agreements/{renewal.Id}/terminate",
            new TerminateAgreementRequest(new DateOnly(2028, 7, 31), "Again"));
        again.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [PostgresFact]
    public async Task Tenant_WithCurrentAgreement_CannotBeDeleted_ButCanBeDisabled()
    {
        using var client = await factory.CreateAdminClientAsync();
        var hotel = await client.CreateHotelAsync();
        var tenant = await client.CreateTenantAsync();
        await client.CreateAgreementAsync(TestData.Agreement(hotel.Id, tenant.Id, "D-1") with { AgreementEndDate = null });

        (await client.DeleteAsync($"/api/v1/tenants/{tenant.Id}")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var disabled = await client.PostOkAsync<TenantResponse>($"/api/v1/tenants/{tenant.Id}/disable");
        disabled.IsActive.Should().BeFalse();

        var activeOnly = await client.GetFromJsonAsync<PagedResult<TenantResponse>>($"/api/v1/tenants?isActive=true&search={tenant.TenantCode}");
        activeOnly!.Items.Should().BeEmpty();
    }

    [PostgresFact]
    public async Task ExistingTenantMigration_RequiresOriginalStartDate_AndOpeningBalanceIsRecorded()
    {
        using var client = await factory.CreateAdminClientAsync();
        var missing = await client.PostAsJsonAsync("/api/v1/tenants", TestData.Tenant() with { ExistingTenantBeforeSystem = true });
        missing.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var hotel = await client.CreateHotelAsync();
        var tenant = await client.CreateTenantAsync(TestData.Tenant() with
        {
            ExistingTenantBeforeSystem = true,
            OriginalRentalStartDate = new DateOnly(2019, 6, 1),
            MigrationRemarks = "Migrated from manual ledger",
        });
        var balance = await client.PostCreatedAsync<OpeningBalanceResponse>("/api/v1/opening-balances", new OpeningBalanceRequest
        {
            HotelId = hotel.Id,
            TenantId = tenant.Id,
            AsOfDate = new DateOnly(2026, 10, 31),
            Amount = 150000.50m,
            Reference = "Ledger folio 12",
        });

        balance.Amount.Should().Be(150000.50m);
        balance.TenantName.Should().Be(tenant.DisplayName);
    }

    [PostgresFact]
    public async Task AgreementDocument_AcceptsPdf()
    {
        using var client = await factory.CreateAdminClientAsync();
        var hotel = await client.CreateHotelAsync();
        var tenant = await client.CreateTenantAsync();
        var agreement = await client.CreateAgreementAsync(TestData.Agreement(hotel.Id, tenant.Id, "P-1"));
        var pdf = new ByteArrayContent("%PDF-1.7\n%test\n"u8.ToArray());
        pdf.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");

        var upload = await client.PutAsync($"/api/v1/rental-agreements/{agreement.Id}/document",
            new MultipartFormDataContent { { pdf, "file", "lease.pdf" } });

        upload.StatusCode.Should().Be(HttpStatusCode.OK);
        (await upload.Content.ReadFromJsonAsync<RentalAgreementResponse>())!.HasDocument.Should().BeTrue();
        var download = await client.GetAsync($"/api/v1/rental-agreements/{agreement.Id}/document");
        download.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
    }
}
