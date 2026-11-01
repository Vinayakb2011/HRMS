using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using HotelRental.Contracts.Audit;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Hotels;
using HotelRental.IntegrationTests.Infrastructure;

namespace HotelRental.IntegrationTests.Hotels;

public sealed class HotelTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [PostgresFact]
    public async Task Create_Update_Disable_Delete_IsAudited_AndDeletedHotelIsHidden()
    {
        using var client = await factory.CreateAdminClientAsync();
        var created = await CreateHotelAsync(client);

        var update = TestData.Hotel(created.HotelCode) with { DisplayName = "Grand Palace Pune", RowVersion = created.RowVersion };
        var updated = await (await client.PutAsJsonAsync($"/api/v1/hotels/{created.Id}", update)).Content.ReadFromJsonAsync<HotelResponse>();
        updated!.DisplayName.Should().Be("Grand Palace Pune");

        (await client.PostAsync($"/api/v1/hotels/{created.Id}/disable", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.DeleteAsync($"/api/v1/hotels/{created.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetAsync($"/api/v1/hotels/{created.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var audit = await client.GetFromJsonAsync<PagedResult<AuditLogResponse>>(
            $"/api/v1/audit-logs?entityType=Hotel&entityId={created.Id}&pageSize=10");
        audit!.Items.Select(a => a.Action).Should().BeEquivalentTo(["Create", "Update", "Disable", "LogicalDelete"]);
        audit.Items.Single(a => a.Action == "Update").ChangedFieldsJson.Should().Contain("DisplayName");
        audit.Items.Should().OnlyContain(a => a.UserName == ApiFactory.AdminEmail);
    }

    [PostgresFact]
    public async Task Update_WithStaleRowVersion_ReturnsConflict()
    {
        using var client = await factory.CreateAdminClientAsync();
        var created = await CreateHotelAsync(client);
        var first = TestData.Hotel(created.HotelCode) with { City = "Mumbai", RowVersion = created.RowVersion };
        (await client.PutAsJsonAsync($"/api/v1/hotels/{created.Id}", first)).EnsureSuccessStatusCode();

        var stale = TestData.Hotel(created.HotelCode) with { City = "Nagpur", RowVersion = created.RowVersion };
        (await client.PutAsJsonAsync($"/api/v1/hotels/{created.Id}", stale)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [PostgresFact]
    public async Task Create_WithInvalidOrMismatchedTaxIdentifiers_ReturnsValidationErrors()
    {
        using var client = await factory.CreateAdminClientAsync();

        var badChecksum = await client.PostAsJsonAsync("/api/v1/hotels", TestData.Hotel() with { GstNumber = "27AAPFU0939F1ZA" });
        badChecksum.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await badChecksum.Content.ReadAsStringAsync()).Should().Contain("GSTIN");

        var wrongState = await client.PostAsJsonAsync("/api/v1/hotels", TestData.Hotel() with { StateCode = "29" });
        wrongState.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var badPan = await client.PostAsJsonAsync("/api/v1/hotels", TestData.Hotel() with { PanNumber = "ABCDE1234X" });
        badPan.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [PostgresFact]
    public async Task Create_WithDuplicateCode_ReturnsConflict()
    {
        using var client = await factory.CreateAdminClientAsync();
        var created = await CreateHotelAsync(client);

        var duplicate = await client.PostAsJsonAsync("/api/v1/hotels", TestData.Hotel(created.HotelCode));

        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [PostgresFact]
    public async Task BankAccounts_AllowOnlyOneDefault_AndMaskAccountNumberInAudit()
    {
        using var client = await factory.CreateAdminClientAsync();
        var hotel = await CreateHotelAsync(client);
        var first = await CreateAccountAsync(client, hotel.Id, TestData.BankAccount(isDefault: true, name: "First"));
        var second = await CreateAccountAsync(client, hotel.Id, TestData.BankAccount(isDefault: true, name: "Second"));

        var accounts = await client.GetFromJsonAsync<List<BankAccountResponse>>($"/api/v1/hotels/{hotel.Id}/bank-accounts");
        accounts!.Where(a => a.IsDefaultForInvoice).Select(a => a.Id).Should().Equal(second.Id);

        (await client.PostAsync($"/api/v1/hotels/{hotel.Id}/bank-accounts/{first.Id}/set-default", null)).EnsureSuccessStatusCode();
        accounts = await client.GetFromJsonAsync<List<BankAccountResponse>>($"/api/v1/hotels/{hotel.Id}/bank-accounts");
        accounts!.Where(a => a.IsDefaultForInvoice).Select(a => a.Id).Should().Equal(first.Id);

        var audit = await client.GetFromJsonAsync<PagedResult<AuditLogResponse>>(
            $"/api/v1/audit-logs?entityType=HotelBankAccount&entityId={first.Id}&action=Create");
        audit!.Items.Single().NewValuesJson.Should().Contain("********9012").And.NotContain("123456789012");
    }

    [PostgresFact]
    public async Task BankAccount_RequiresUpiId_WhenQrCodeIsEnabled()
    {
        using var client = await factory.CreateAdminClientAsync();
        var hotel = await CreateHotelAsync(client);

        var response = await client.PostAsJsonAsync($"/api/v1/hotels/{hotel.Id}/bank-accounts",
            TestData.BankAccount() with { UpiId = null, IncludeUpiQrCodeOnInvoice = true });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [PostgresFact]
    public async Task Logo_AcceptsPng_AndRejectsMismatchedContent()
    {
        using var client = await factory.CreateAdminClientAsync();
        var hotel = await CreateHotelAsync(client);

        var accepted = await client.PutAsync($"/api/v1/hotels/{hotel.Id}/logo", Upload(TestData.PngBytes, "../../logo.png"));
        accepted.StatusCode.Should().Be(HttpStatusCode.OK);
        (await accepted.Content.ReadFromJsonAsync<HotelResponse>())!.HasLogo.Should().BeTrue();

        var download = await client.GetAsync($"/api/v1/hotels/{hotel.Id}/logo");
        download.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await download.Content.ReadAsByteArrayAsync()).Should().Equal(TestData.PngBytes);

        var disguised = await client.PutAsync($"/api/v1/hotels/{hotel.Id}/logo", Upload("MZ executable"u8.ToArray(), "logo.png"));
        disguised.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var wrongType = await client.PutAsync($"/api/v1/hotels/{hotel.Id}/logo", Upload(TestData.PngBytes, "logo.exe"));
        wrongType.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [PostgresFact]
    public async Task ReadinessProbe_IncludesDatabaseAndStorage()
    {
        using var client = factory.CreateApiClient();
        (await client.GetAsync("/health/ready")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task<HotelResponse> CreateHotelAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/v1/hotels", TestData.Hotel());
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<HotelResponse>())!;
    }

    private static async Task<BankAccountResponse> CreateAccountAsync(HttpClient client, Guid hotelId, BankAccountRequest request)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/hotels/{hotelId}/bank-accounts", request);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<BankAccountResponse>())!;
    }

    private static MultipartFormDataContent Upload(byte[] bytes, string fileName)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return new MultipartFormDataContent { { file, "file", fileName } };
    }
}
