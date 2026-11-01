using System.Net.Http.Json;
using HotelRental.Contracts.Charges;
using HotelRental.Contracts.Hotels;
using HotelRental.Contracts.Tenants;

namespace HotelRental.IntegrationTests.Infrastructure;

public sealed record BillingScenario(
    HotelResponse Hotel, TenantResponse Tenant, RentalAgreementResponse Agreement, Dictionary<string, ChargeTypeResponse> ChargeTypes);

public static class BillingScenarios
{
    public const int Year = 2026;
    public const int Month = 11;

    /// <summary>Hotel with a default bank account, one tenant and agreement with RENT 75,000 + MAINT 450 sq.ft @ 12.50 (+ optional ELEC).</summary>
    public static async Task<BillingScenario> CreateAsync(HttpClient client, bool withElectricity = false, bool interState = false)
    {
        var types = (await client.GetFromJsonAsync<List<ChargeTypeResponse>>("/api/v1/charge-types"))!.ToDictionary(t => t.Code);
        var hotel = await client.CreateHotelAsync();
        await client.PostCreatedAsync<BankAccountResponse>($"/api/v1/hotels/{hotel.Id}/bank-accounts", TestData.BankAccount(isDefault: true));
        var tenant = await client.CreateTenantAsync(TestData.Tenant(stateCode: interState ? "29" : "27", igst: interState));
        var agreement = await client.CreateAgreementAsync(TestData.Agreement(hotel.Id, tenant.Id, $"U-{Guid.NewGuid():N}"[..8]));

        await AddConfigAsync(client, agreement, types["RENT"].Id, fixedAmount: 75000);
        await AddConfigAsync(client, agreement, types["MAINT"].Id, rate: 12.5m);
        if (withElectricity)
        {
            await AddConfigAsync(client, agreement, types["ELEC"].Id);
        }

        return new BillingScenario(hotel, tenant, agreement, types);
    }

    public static Task<ChargeConfigurationResponse> AddConfigAsync(HttpClient client, RentalAgreementResponse agreement, Guid chargeTypeId,
        decimal? fixedAmount = null, decimal? rate = null, string invoiceMode = "SeparateInvoice") =>
        client.PostCreatedAsync<ChargeConfigurationResponse>("/api/v1/tenant-charge-configurations", new ChargeConfigurationRequest
        {
            RentalAgreementId = agreement.Id,
            ChargeTypeId = chargeTypeId,
            FixedAmount = fixedAmount,
            RatePerSquareFoot = rate,
            CgstRate = 9,
            SgstRate = 9,
            IgstRate = 18,
            InvoiceMode = invoiceMode,
            EffectiveFrom = agreement.AgreementStartDate,
        });
}
