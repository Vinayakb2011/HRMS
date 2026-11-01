using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using FluentAssertions;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Invoices;
using HotelRental.IntegrationTests.Infrastructure;
using static HotelRental.IntegrationTests.Infrastructure.BillingScenarios;

namespace HotelRental.IntegrationTests.Billing;

public sealed class InvoicePdfTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [PostgresFact]
    public async Task GeneratedInvoice_HasAStoredPdf_WithMatchingChecksum()
    {
        using var client = await factory.CreateAdminClientAsync();
        var invoice = await GenerateRentInvoiceAsync(client);

        invoice.Summary.HasPdf.Should().BeTrue();
        var response = await client.GetAsync($"/api/v1/invoices/{invoice.Summary.Id}/pdf?download=true");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        response.Content.Headers.ContentDisposition!.FileNameStar.Should().Be("RENT-2026-27-000001.pdf");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        System.Text.Encoding.ASCII.GetString(bytes, 0, 5).Should().Be("%PDF-");
        Convert.ToHexString(SHA256.HashData(bytes)).Should().Be(invoice.PdfChecksum);
    }

    [PostgresFact]
    public async Task TamperedPdf_FailsTheIntegrityCheck_AndRegenerationRestoresIt()
    {
        using var client = await factory.CreateAdminClientAsync();
        var invoice = await GenerateRentInvoiceAsync(client);
        var stored = Directory.EnumerateFiles(factory.StorageRoot, "*.pdf", SearchOption.AllDirectories)
            .Single(path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) == invoice.PdfChecksum);

        await File.AppendAllTextAsync(stored, "tampered");
        (await client.GetAsync($"/api/v1/invoices/{invoice.Summary.Id}/pdf")).StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await client.PostAsync($"/api/v1/invoices/{invoice.Summary.Id}/pdf/regenerate", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var regenerated = await client.GetFromJsonAsync<InvoiceDetailResponse>($"/api/v1/invoices/{invoice.Summary.Id}");
        regenerated!.Summary.TotalAmount.Should().Be(invoice.Summary.TotalAmount, "regenerating a PDF never changes financial values");
        (await client.GetAsync($"/api/v1/invoices/{invoice.Summary.Id}/pdf")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [PostgresFact]
    public async Task PdfGeneration_IsAudited()
    {
        using var client = await factory.CreateAdminClientAsync();
        var invoice = await GenerateRentInvoiceAsync(client);

        var audit = await client.GetFromJsonAsync<PagedResult<HotelRental.Contracts.Audit.AuditLogResponse>>(
            $"/api/v1/audit-logs?entityType=Invoice&entityId={invoice.Summary.Id}&action=PdfGeneration");
        audit!.Items.Should().ContainSingle().Which.NewValuesJson.Should().Contain(invoice.PdfChecksum!);
    }

    private static async Task<InvoiceDetailResponse> GenerateRentInvoiceAsync(HttpClient client)
    {
        var scenario = await CreateAsync(client);
        await client.PostOkAsync<HotelRental.Contracts.Billing.ExecutionResponse>("/api/v1/scheduler/run",
            new HotelRental.Contracts.Billing.BillingRunRequest { BillingYear = Year, BillingMonth = Month, HotelId = scenario.Hotel.Id });
        var invoices = await client.GetFromJsonAsync<PagedResult<InvoiceSummaryResponse>>($"/api/v1/invoices?hotelId={scenario.Hotel.Id}");
        var rent = invoices!.Items.Single(i => i.InvoiceCategory == "MonthlyRental");
        return (await client.GetFromJsonAsync<InvoiceDetailResponse>($"/api/v1/invoices/{rent.Id}"))!;
    }
}
