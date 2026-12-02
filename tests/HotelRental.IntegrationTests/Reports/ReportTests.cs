using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DocumentFormat.OpenXml.Packaging;
using FluentAssertions;
using HotelRental.Contracts.Auth;
using HotelRental.Contracts.Billing;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Dashboard;
using HotelRental.Contracts.Invoices;
using HotelRental.Contracts.Reports;
using HotelRental.Contracts.Tenants;
using HotelRental.Contracts.Users;
using HotelRental.IntegrationTests.Infrastructure;
using static HotelRental.IntegrationTests.Infrastructure.BillingScenarios;

namespace HotelRental.IntegrationTests.Reports;

public sealed record ReportPayload(string Subtitle, int RowCount, bool Truncated, Dictionary<string, decimal> Totals, List<Dictionary<string, JsonElement>> Rows);

internal static class ReportHelpers
{
    public static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Now);
    public static readonly DateOnly PeriodStart = new(Year, Month, 1);

    /// <summary>Covers the billing month and today (credit notes are dated on the day they are raised).</summary>
    public static string Range => $"fromDate={Min(PeriodStart, Today):yyyy-MM-dd}&toDate={Max(PeriodStart.AddMonths(1).AddDays(-1), Today):yyyy-MM-dd}";

    public static async Task<ReportPayload> ReportAsync(this HttpClient client, string code, string query)
    {
        var response = await client.GetAsync($"/api/v1/reports/{code}?{query}");
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ReportPayload>())!;
    }

    public static async Task<List<InvoiceSummaryResponse>> BillAsync(this HttpClient client, BillingScenario scenario)
    {
        await client.PostOkAsync<ExecutionResponse>("/api/v1/scheduler/run",
            new BillingRunRequest { BillingYear = Year, BillingMonth = Month, HotelId = scenario.Hotel.Id });
        return (await client.GetFromJsonAsync<PagedResult<InvoiceSummaryResponse>>($"/api/v1/invoices?hotelId={scenario.Hotel.Id}&pageSize=50"))!.Items.ToList();
    }

    public static Task<InvoiceDetailResponse> PayAsync(this HttpClient client, InvoiceSummaryResponse invoice, decimal amount, DateOnly date) =>
        client.PostOkAsync<InvoiceDetailResponse>($"/api/v1/invoices/{invoice.Id}/payments",
            new RecordPaymentRequest { PaymentDate = date, Amount = amount, PaymentMode = "BankTransfer", Reference = "UTR-REPORT" });

    public static decimal Money(this Dictionary<string, JsonElement> row, string key) => row[key].ValueKind == JsonValueKind.Null ? 0 : row[key].GetDecimal();

    public static string? Text(this Dictionary<string, JsonElement> row, string key) => row[key].ValueKind == JsonValueKind.Null ? null : row[key].ToString();

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;
}

public sealed class ReportTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [PostgresFact]
    public async Task BillingReports_ShowTheMonthWithGstSplit_AndCreditNotesReduceGst()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);
        var invoices = await client.BillAsync(scenario);
        var hotel = $"hotelId={scenario.Hotel.Id}";

        var register = await client.ReportAsync("invoice-register", $"{hotel}&billingYear={Year}&billingMonth={Month}");
        register.RowCount.Should().Be(2);
        register.Totals["taxable"].Should().Be(80625m);
        register.Totals["cgst"].Should().Be(7256.25m);
        register.Totals["sgst"].Should().Be(7256.25m);
        register.Totals["igst"].Should().Be(0m);
        register.Totals["total"].Should().Be(95138m);
        register.Rows.Select(r => r.Text("invoiceNumber")).Should().BeEquivalentTo(invoices.Select(i => i.InvoiceNumber));

        var charges = await client.ReportAsync("charge-type-invoices", $"{hotel}&{ReportHelpers.Range}");
        charges.Rows.Single(r => r.Text("charge") == scenario.ChargeTypes["RENT"].Name).Money("taxable").Should().Be(75000m);
        charges.Rows.Single(r => r.Text("charge") == scenario.ChargeTypes["MAINT"].Name).Money("cgst").Should().Be(506.25m);

        var rent = invoices.Single(i => i.InvoiceCategory == "MonthlyRental");
        await client.PostCreatedAsync<InvoiceDetailResponse>($"/api/v1/invoices/{rent.Id}/notes", new CreateNoteRequest
        {
            Category = "CreditNote",
            Reason = "Rent waiver",
            Lines = [new NoteLineRequest { Description = "Rent waiver", TaxableAmount = 1000, GstRate = 18 }],
        });

        var gst = await client.ReportAsync("gst-summary", $"{hotel}&{ReportHelpers.Range}");
        gst.Totals["taxable"].Should().Be(79625m, "the credit note's taxable value is deducted");
        gst.Totals["cgst"].Should().Be(7166.25m);
        gst.Totals["tax"].Should().Be(14332.50m);
        gst.Totals["total"].Should().Be(93958m);
        gst.Rows.Should().OnlyContain(r => r.Text("gstin") == scenario.Hotel.GstNumber);

        var detail = await client.ReportAsync("gst-detail", $"{hotel}&{ReportHelpers.Range}");
        var note = detail.Rows.Single(r => r.Text("type") == "Credit note");
        note.Money("taxable").Should().Be(-1000m);
        note.Money("cgst").Should().Be(-90m);
        note.Money("rate").Should().Be(18m);
        detail.Totals["taxable"].Should().Be(79625m);

        var byTenant = await client.ReportAsync("tenant-invoices", $"{hotel}&{ReportHelpers.Range}");
        byTenant.Rows.Should().ContainSingle().Which.Money("total").Should().Be(93958m);
        var byHotel = await client.ReportAsync("hotel-invoices", $"{hotel}&{ReportHelpers.Range}");
        byHotel.Rows.Should().ContainSingle().Which.Money("creditNotes").Should().Be(1);
    }

    [PostgresFact]
    public async Task CancelledInvoices_AreListedOnlyOnRequest_AndNeverCounted()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);
        var invoices = await client.BillAsync(scenario);
        var maintenance = invoices.Single(i => i.InvoiceCategory == "MaintenanceCharges");
        await client.PostOkAsync<InvoiceDetailResponse>($"/api/v1/invoices/{maintenance.Id}/cancel", new CancelInvoiceRequest("Raised in error"));
        var query = $"hotelId={scenario.Hotel.Id}&billingYear={Year}&billingMonth={Month}";

        (await client.ReportAsync("invoice-register", query)).RowCount.Should().Be(1);
        var withCancelled = await client.ReportAsync("invoice-register", query + "&includeCancelled=true");
        withCancelled.RowCount.Should().Be(2);
        withCancelled.Totals["total"].Should().Be(88500m);
        withCancelled.Subtitle.Should().Contain("totals exclude cancelled");
    }

    [PostgresFact]
    public async Task Ageing_IsRebuiltAsOfTheChosenDate()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);
        var rent = (await client.BillAsync(scenario)).Single(i => i.InvoiceCategory == "MonthlyRental");
        await client.PayAsync(rent, 50000, new DateOnly(Year, Month, 15));
        var hotel = $"hotelId={scenario.Hotel.Id}";

        var beforeDue = await client.ReportAsync("outstanding-ageing", $"{hotel}&asOfDate={Year}-{Month:00}-05");
        beforeDue.Totals["notDue"].Should().Be(95138m);
        beforeDue.Totals["days0to30"].Should().Be(0m);

        var beforePayment = await client.ReportAsync("outstanding-ageing", $"{hotel}&asOfDate={Year}-{Month:00}-12");
        var rentRow = beforePayment.Rows.Single(r => r.Text("invoiceNumber") == rent.InvoiceNumber);
        rentRow.Money("days0to30").Should().Be(88500m, "the payment on the 15th is after the as-of date");
        rentRow.Money("daysOverdue").Should().Be(2);

        var afterPayment = await client.ReportAsync("outstanding-ageing", $"{hotel}&asOfDate={Year}-{Month:00}-20");
        afterPayment.Rows.Single(r => r.Text("invoiceNumber") == rent.InvoiceNumber).Money("balance").Should().Be(38500m);
        afterPayment.Totals["balance"].Should().Be(45138m);
    }

    [PostgresFact]
    public async Task TenantStatement_CarriesOpeningBalance_AndRunsTheBalance()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);
        await client.PostCreatedAsync<OpeningBalanceResponse>("/api/v1/opening-balances", new OpeningBalanceRequest
        {
            HotelId = scenario.Hotel.Id, TenantId = scenario.Tenant.Id, AsOfDate = new DateOnly(2026, 4, 1), Amount = 10000, Reference = "OB-1",
        });
        var rent = (await client.BillAsync(scenario)).Single(i => i.InvoiceCategory == "MonthlyRental");
        await client.PayAsync(rent, 50000, new DateOnly(Year, Month, 15));

        var full = await client.ReportAsync("tenant-statement", $"tenantId={scenario.Tenant.Id}&fromDate=2026-04-01&toDate={Year}-{Month:00}-30");
        full.Rows.Select(r => r.Text("type")).Should().Equal("Brought forward", "Opening balance", "Invoice", "Invoice", "Payment");
        full.Rows[^1].Money("balance").Should().Be(55138m);
        full.Totals["debit"].Should().Be(105138m);
        full.Totals["credit"].Should().Be(50000m);
        full.Subtitle.Should().Contain("₹55,138.00 receivable");

        var fromMidMonth = await client.ReportAsync("tenant-statement", $"tenantId={scenario.Tenant.Id}&fromDate={Year}-{Month:00}-02&toDate={Year}-{Month:00}-30");
        fromMidMonth.Rows[0].Money("balance").Should().Be(105138m, "earlier entries are brought forward");
        fromMidMonth.Rows[^1].Money("balance").Should().Be(55138m);

        (await client.GetAsync("/api/v1/reports/tenant-statement")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [PostgresFact]
    public async Task Exports_ProduceCsvExcelAndPdf_AndAreAudited()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);
        var invoices = await client.BillAsync(scenario);
        var query = $"hotelId={scenario.Hotel.Id}&billingYear={Year}&billingMonth={Month}";

        var csv = await client.GetAsync($"/api/v1/reports/invoice-register/export?format=csv&{query}");
        csv.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        csv.Content.Headers.ContentDisposition!.FileNameStar.Should().StartWith("invoice-register-").And.EndWith(".csv");
        var csvBytes = await csv.Content.ReadAsByteArrayAsync();
        csvBytes.Take(3).Should().Equal(0xEF, 0xBB, 0xBF);
        var csvText = Encoding.UTF8.GetString(csvBytes);
        csvText.Should().Contain("Invoice,Date,Due,Type,Tenant").And.Contain(invoices[0].InvoiceNumber).And.Contain("Total,");

        var xlsx = await client.GetAsync($"/api/v1/reports/invoice-register/export?format=xlsx&{query}");
        xlsx.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        using (var workbook = SpreadsheetDocument.Open(new MemoryStream(await xlsx.Content.ReadAsByteArrayAsync()), false))
        {
            var texts = workbook.WorkbookPart!.WorksheetParts.Single().Worksheet!.Descendants<DocumentFormat.OpenXml.Spreadsheet.Text>().Select(t => t.Text).ToList();
            texts.Should().Contain("Monthly invoice register").And.Contain(invoices[0].InvoiceNumber);
        }

        var pdf = await client.GetByteArrayAsync($"/api/v1/reports/invoice-register/export?format=pdf&{query}");
        Encoding.ASCII.GetString(pdf, 0, 5).Should().Be("%PDF-");

        (await client.GetAsync($"/api/v1/reports/invoice-register/export?format=docx&{query}")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var audit = await client.GetFromJsonAsync<PagedResult<HotelRental.Contracts.Audit.AuditLogResponse>>("/api/v1/audit-logs?action=ReportExport&pageSize=50");
        audit!.Items.Where(a => a.EntityId == "invoice-register").Should().HaveCountGreaterThanOrEqualTo(3);
    }

    [PostgresFact]
    public async Task AuditReport_NeedsAuditPermission_AndBadInputIsRejected()
    {
        using var admin = await factory.CreateAdminClientAsync();
        using var accounts = await SignInAsNewUserAsync(admin, "AccountsUser");

        var visible = await accounts.GetFromJsonAsync<List<ReportDefinitionResponse>>("/api/v1/reports");
        visible!.Select(r => r.Code).Should().Contain("invoice-register").And.Contain("outstanding-ageing").And.NotContain("audit");
        (await accounts.GetAsync("/api/v1/reports/audit")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await accounts.GetAsync("/api/v1/reports/audit/export?format=csv")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.ReportAsync("audit", "")).Rows.Should().NotBeEmpty();

        (await admin.GetAsync("/api/v1/reports/no-such-report")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.GetAsync("/api/v1/reports/collections?fromDate=2026-12-01&toDate=2026-11-01")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await admin.GetAsync("/api/v1/reports/invoice-register?status=Nonsense")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [PostgresFact]
    public async Task EveryReport_RunsWithDefaultFilters()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);
        var definitions = await client.GetFromJsonAsync<List<ReportDefinitionResponse>>("/api/v1/reports");

        definitions!.Should().HaveCount(16);
        foreach (var report in definitions)
        {
            var query = report.Filters.Contains(ReportFilters.TenantRequired) ? $"tenantId={scenario.Tenant.Id}" : string.Empty;
            var response = await client.GetAsync($"/api/v1/reports/{report.Code}?{query}");
            response.StatusCode.Should().Be(HttpStatusCode.OK, $"{report.Code}: {await response.Content.ReadAsStringAsync()}");
        }
    }

    private async Task<HttpClient> SignInAsNewUserAsync(HttpClient admin, string role)
    {
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@test.local";
        await admin.PostCreatedAsync<UserResponse>("/api/v1/users", new CreateUserRequest(email, role, [role], "Temporary-Pass#2026"));
        var client = factory.CreateApiClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "Temporary-Pass#2026"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await login.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken);
        var changed = await client.PostAsJsonAsync("/api/v1/auth/change-password", new ChangePasswordRequest("Temporary-Pass#2026", "Permanent-Pass#2026"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await changed.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken);
        return client;
    }
}

/// <summary>Own database so the portfolio-wide dashboard figures are exact.</summary>
public sealed class DashboardTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [PostgresFact]
    public async Task Dashboard_ReportsMonthBilling_Collections_AndReceivables()
    {
        using var client = await factory.CreateAdminClientAsync();
        var scenario = await CreateAsync(client);
        var rent = (await client.BillAsync(scenario)).Single(i => i.InvoiceCategory == "MonthlyRental");
        await client.PayAsync(rent, 50000, new DateOnly(Year, Month, 15));

        var dashboard = await client.GetFromJsonAsync<DashboardResponse>($"/api/v1/dashboard?year={Year}&month={Month}");

        dashboard!.ActiveHotels.Should().Be(1);
        dashboard.ActiveTenants.Should().Be(1);
        dashboard.ActiveAgreements.Should().Be(1);
        dashboard.InvoiceCount.Should().Be(2);
        dashboard.MonthlyTaxableAmount.Should().Be(80625m);
        dashboard.MonthlyTaxAmount.Should().Be(14512.50m);
        dashboard.MonthlyInvoiceTotal.Should().Be(95138m);
        dashboard.CollectedThisMonth.Should().Be(50000m);
        dashboard.OutstandingAmount.Should().Be(45138m);
        dashboard.OutstandingCount.Should().Be(2);
        var overdue = ReportHelpers.Today > new DateOnly(Year, Month, 10);
        dashboard.OverdueAmount.Should().Be(overdue ? 45138m : 0m);
        dashboard.LastExecution!.TotalInvoices.Should().Be(2);
        dashboard.Trend.Should().HaveCount(6);
        dashboard.Trend[^1].Should().Be(new DashboardTrendPoint(Year, Month, 95138m, 50000m));
    }
}
