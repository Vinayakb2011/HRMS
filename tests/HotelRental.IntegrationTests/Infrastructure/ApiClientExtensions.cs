using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using HotelRental.Contracts.Hotels;
using HotelRental.Contracts.Tenants;

namespace HotelRental.IntegrationTests.Infrastructure;

public static class ApiClientExtensions
{
    public static async Task<T> PostCreatedAsync<T>(this HttpClient client, string url, object request)
    {
        var response = await client.PostAsJsonAsync(url, request);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public static async Task<T> PostOkAsync<T>(this HttpClient client, string url, object? request = null)
    {
        var response = request is null ? await client.PostAsync(url, null) : await client.PostAsJsonAsync(url, request);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public static async Task<T> PutOkAsync<T>(this HttpClient client, string url, object request)
    {
        var response = await client.PutAsJsonAsync(url, request);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public static Task<HotelResponse> CreateHotelAsync(this HttpClient client, HotelRequest? request = null) =>
        client.PostCreatedAsync<HotelResponse>("/api/v1/hotels", request ?? TestData.Hotel());

    public static Task<TenantResponse> CreateTenantAsync(this HttpClient client, TenantRequest? request = null) =>
        client.PostCreatedAsync<TenantResponse>("/api/v1/tenants", request ?? TestData.Tenant());

    public static Task<RentalAgreementResponse> CreateAgreementAsync(this HttpClient client, RentalAgreementRequest request) =>
        client.PostCreatedAsync<RentalAgreementResponse>("/api/v1/rental-agreements", request);
}
