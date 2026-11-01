using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using HotelRental.Contracts.Charges;
using HotelRental.Contracts.Tenants;
using HotelRental.IntegrationTests.Infrastructure;

namespace HotelRental.IntegrationTests.Charges;

public sealed class ChargeTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [PostgresFact]
    public async Task DefaultChargeTypes_AreSeeded_AndBuiltInCodesAreProtected()
    {
        using var client = await factory.CreateAdminClientAsync();

        var types = (await client.GetFromJsonAsync<List<ChargeTypeResponse>>("/api/v1/charge-types"))!;
        types.Select(t => t.Code).Should().Contain(["RENT", "MAINT", "WATER", "TOWER", "ELEC"]);
        types.Single(t => t.Code == "ELEC").RequiresMonthlyManualEntry.Should().BeTrue();

        var rent = types.Single(t => t.Code == "RENT");
        var rename = await client.PutAsJsonAsync($"/api/v1/charge-types/{rent.Id}", new ChargeTypeRequest
        {
            Code = "RENTAL", Name = rent.Name, CalculationMethod = rent.CalculationMethod, InvoiceCategory = rent.InvoiceCategory,
            RowVersion = rent.RowVersion,
        });
        rename.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await client.DeleteAsync($"/api/v1/charge-types/{rent.Id}")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [PostgresFact]
    public async Task CustomChargeType_CanBeAdded_WithoutSchemaChanges()
    {
        using var client = await factory.CreateAdminClientAsync();

        var parking = await client.PostCreatedAsync<ChargeTypeResponse>("/api/v1/charge-types", new ChargeTypeRequest
        {
            Code = $"PARK{Guid.NewGuid():N}"[..8], Name = "Parking", CalculationMethod = "FixedMonthlyAmount", InvoiceCategory = "OtherCharges",
        });
        parking.IsSystem.Should().BeFalse();

        var formula = await client.PostAsJsonAsync("/api/v1/charge-types", new ChargeTypeRequest
        {
            Code = "FORM1", Name = "Formula", CalculationMethod = "FormulaBased",
        });
        formula.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [PostgresFact]
    public async Task Preview_UsesBackendCalculation_ForIntraAndInterStateTenants()
    {
        using var client = await factory.CreateAdminClientAsync();
        var types = await client.GetFromJsonAsync<List<ChargeTypeResponse>>("/api/v1/charge-types");
        var maintenance = types!.Single(t => t.Code == "MAINT");
        var hotel = await client.CreateHotelAsync();
        var local = await client.CreateTenantAsync();
        var outOfState = await client.CreateTenantAsync(TestData.Tenant(stateCode: "29", igst: true));
        var localAgreement = await client.CreateAgreementAsync(TestData.Agreement(hotel.Id, local.Id, "M-1"));
        var remoteAgreement = await client.CreateAgreementAsync(TestData.Agreement(hotel.Id, outOfState.Id, "M-2"));

        var localConfig = await CreateMaintenanceAsync(client, localAgreement, maintenance.Id);
        var remoteConfig = await CreateMaintenanceAsync(client, remoteAgreement, maintenance.Id);

        var intra = await client.GetFromJsonAsync<ChargePreviewResponse>($"/api/v1/tenant-charge-configurations/{localConfig.Id}/preview");
        intra!.TaxableAmount.Should().Be(5625m);
        intra.CgstAmount.Should().Be(506.25m);
        intra.SgstAmount.Should().Be(506.25m);
        intra.IgstAmount.Should().Be(0m);
        intra.TotalAmount.Should().Be(6637.50m);

        var inter = await client.GetFromJsonAsync<ChargePreviewResponse>($"/api/v1/tenant-charge-configurations/{remoteConfig.Id}/preview");
        inter!.TaxMode.Should().Be("InterState");
        inter.IgstAmount.Should().Be(1012.50m);
        inter.CgstAmount.Should().Be(0m);
    }

    [PostgresFact]
    public async Task OverlappingConfigurations_ForTheSameCharge_AreRejected_ButSequentialOnesAreAllowed()
    {
        using var client = await factory.CreateAdminClientAsync();
        var rent = (await client.GetFromJsonAsync<List<ChargeTypeResponse>>("/api/v1/charge-types"))!.Single(t => t.Code == "RENT");
        var hotel = await client.CreateHotelAsync();
        var tenant = await client.CreateTenantAsync();
        var agreement = await client.CreateAgreementAsync(TestData.Agreement(hotel.Id, tenant.Id, "E-1"));
        var first = Rent(agreement.Id, rent.Id, new DateOnly(2024, 4, 1), new DateOnly(2026, 12, 31), 75000);
        await client.PostCreatedAsync<ChargeConfigurationResponse>("/api/v1/tenant-charge-configurations", first);

        var overlap = await client.PostAsJsonAsync("/api/v1/tenant-charge-configurations",
            Rent(agreement.Id, rent.Id, new DateOnly(2026, 12, 1), null, 80000));
        overlap.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var escalated = await client.PostCreatedAsync<ChargeConfigurationResponse>("/api/v1/tenant-charge-configurations",
            Rent(agreement.Id, rent.Id, new DateOnly(2027, 1, 1), null, 80000));
        escalated.FixedAmount.Should().Be(80000);
    }

    [PostgresFact]
    public async Task Renewal_CopiesCurrentChargeConfigurations_WithNewRent()
    {
        using var client = await factory.CreateAdminClientAsync();
        var rent = (await client.GetFromJsonAsync<List<ChargeTypeResponse>>("/api/v1/charge-types"))!.Single(t => t.Code == "RENT");
        var hotel = await client.CreateHotelAsync();
        var tenant = await client.CreateTenantAsync();
        var agreement = await client.CreateAgreementAsync(TestData.Agreement(hotel.Id, tenant.Id, "C-1"));
        await client.PostCreatedAsync<ChargeConfigurationResponse>("/api/v1/tenant-charge-configurations",
            Rent(agreement.Id, rent.Id, new DateOnly(2024, 4, 1), null, 75000));

        var renewal = await client.PostCreatedAsync<RentalAgreementResponse>($"/api/v1/rental-agreements/{agreement.Id}/renew",
            new RenewAgreementRequest
            {
                AgreementNumber = $"AG-C-{Guid.NewGuid():N}"[..14],
                AgreementStartDate = new DateOnly(2027, 4, 1),
                MonthlyRentAmount = 82500,
            });

        var copied = await client.GetFromJsonAsync<List<ChargeConfigurationResponse>>(
            $"/api/v1/tenant-charge-configurations?rentalAgreementId={renewal.Id}");
        copied!.Should().ContainSingle().Which.Should().Match<ChargeConfigurationResponse>(c =>
            c.ChargeTypeCode == "RENT" && c.FixedAmount == 82500 && c.EffectiveFrom == new DateOnly(2027, 4, 1));
    }

    private static Task<ChargeConfigurationResponse> CreateMaintenanceAsync(HttpClient client, RentalAgreementResponse agreement, Guid chargeTypeId) =>
        client.PostCreatedAsync<ChargeConfigurationResponse>("/api/v1/tenant-charge-configurations", new ChargeConfigurationRequest
        {
            RentalAgreementId = agreement.Id,
            ChargeTypeId = chargeTypeId,
            RatePerSquareFoot = 12.5m,
            CgstRate = 9,
            SgstRate = 9,
            IgstRate = 18,
            EffectiveFrom = agreement.AgreementStartDate,
        });

    private static ChargeConfigurationRequest Rent(Guid agreementId, Guid chargeTypeId, DateOnly from, DateOnly? to, decimal amount) => new()
    {
        RentalAgreementId = agreementId,
        ChargeTypeId = chargeTypeId,
        FixedAmount = amount,
        CgstRate = 9,
        SgstRate = 9,
        IgstRate = 18,
        EffectiveFrom = from,
        EffectiveTo = to,
    };
}
