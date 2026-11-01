using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using HotelRental.Application.Email;
using HotelRental.Application.Scheduling;
using HotelRental.Contracts.Auth;
using HotelRental.Contracts.Billing;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Email;
using HotelRental.Contracts.Invoices;
using HotelRental.Contracts.Users;
using HotelRental.Domain.Scheduling;
using HotelRental.Infrastructure.Persistence;
using HotelRental.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static HotelRental.IntegrationTests.Infrastructure.BillingScenarios;

namespace HotelRental.IntegrationTests.Email;

public sealed partial class EmailTests(EmailApiFactory factory) : IClassFixture<EmailApiFactory>
{
    [PostgresFact]
    public async Task BillingRun_QueuesInvoiceEmails_AndDispatchSendsThePdf()
    {
        using var client = await factory.CreateAdminClientAsync();
        var (scenario, invoices) = await BillAsync(client);
        var rent = invoices.Single(i => i.InvoiceCategory == "MonthlyRental");
        rent.InvoiceStatus.Should().Be("QueuedForEmail");

        await DispatchAsync();

        var message = factory.EmailSender.Sent.Single(m => m.Subject.Contains(rent.InvoiceNumber));
        message.Subject.Should().Be($"Invoice {rent.InvoiceNumber} for November 2026 - {scenario.Hotel.DisplayName}");
        message.To.Should().Be("billing@sunrise.example");
        message.Cc.Should().BeEquivalentTo(["accounts@sunrise.example", "owner@sunrise.example"]);
        message.ReplyTo.Should().Be("accounts@hotel.test");
        message.HtmlBody.Should().Contain("₹88,500.00").And.Contain("10-Nov-2026").And.Contain("PDF is attached");
        message.TextBody.Should().Contain(rent.InvoiceNumber);
        message.Attachment!.FileName.Should().Be($"{rent.InvoiceNumber.Replace('/', '-')}.pdf");
        System.Text.Encoding.ASCII.GetString(message.Attachment.Content, 0, 5).Should().Be("%PDF-");

        var sent = await client.GetFromJsonAsync<InvoiceDetailResponse>($"/api/v1/invoices/{rent.Id}");
        sent!.Summary.InvoiceStatus.Should().Be("Sent");
        sent.Summary.SentAt.Should().NotBeNull();
        var history = await client.GetFromJsonAsync<PagedResult<EmailOutboxSummaryResponse>>($"/api/v1/invoices/{rent.Id}/emails");
        history!.Items.Should().ContainSingle().Which.Status.Should().Be("Sent");
    }

    [PostgresFact]
    public async Task TransientFailures_BackOff_ThenDeadLetter_AndAdminRetryDelivers()
    {
        using var client = await factory.CreateAdminClientAsync();
        var (_, invoices) = await BillAsync(client);
        var rent = invoices.Single(i => i.InvoiceCategory == "MonthlyRental");
        var outboxId = (await OutboxForAsync(client, rent.Id)).Id;

        factory.EmailSender.FailNext(1, "NETWORK_ERROR", transient: true);
        await DispatchOneAsync(outboxId);
        var afterFirst = await client.GetFromJsonAsync<EmailOutboxDetailResponse>($"/api/v1/email-outbox/{outboxId}");
        afterFirst!.Summary.Status.Should().Be("Failed");
        afterFirst.Summary.NextAttemptAt.Should().BeAfter(DateTimeOffset.UtcNow.AddMinutes(1));

        factory.EmailSender.FailNext(2, "NETWORK_ERROR", transient: true);
        await DispatchOneAsync(outboxId);
        await DispatchOneAsync(outboxId);
        var dead = await client.GetFromJsonAsync<EmailOutboxDetailResponse>($"/api/v1/email-outbox/{outboxId}");
        dead!.Summary.Status.Should().Be("DeadLetter");
        dead.Attempts.Should().HaveCount(3).And.OnlyContain(a => !a.Succeeded && a.ErrorCode == "NETWORK_ERROR");
        (await client.GetFromJsonAsync<InvoiceDetailResponse>($"/api/v1/invoices/{rent.Id}"))!.Summary.InvoiceStatus.Should().Be("EmailFailed");

        var retried = await client.PostOkAsync<EmailOutboxSummaryResponse>($"/api/v1/email-outbox/{outboxId}/retry");
        retried.Status.Should().Be("Pending");
        await DispatchOneAsync(outboxId);
        (await client.GetFromJsonAsync<EmailOutboxDetailResponse>($"/api/v1/email-outbox/{outboxId}"))!.Summary.Status.Should().Be("Sent");
        (await client.GetFromJsonAsync<InvoiceDetailResponse>($"/api/v1/invoices/{rent.Id}"))!.Summary.InvoiceStatus.Should().Be("Sent");
    }

    [PostgresFact]
    public async Task PermanentFailure_DeadLettersImmediately()
    {
        using var client = await factory.CreateAdminClientAsync();
        var (_, invoices) = await BillAsync(client);
        var outboxId = (await OutboxForAsync(client, invoices[0].Id)).Id;

        factory.EmailSender.FailNext(1, "AUTH_FAILED", transient: false);
        await DispatchOneAsync(outboxId);

        var detail = await client.GetFromJsonAsync<EmailOutboxDetailResponse>($"/api/v1/email-outbox/{outboxId}");
        detail!.Summary.Status.Should().Be("DeadLetter");
        detail.Summary.AttemptCount.Should().Be(1);
        detail.Summary.SanitizedLastError.Should().Be("Simulated AUTH_FAILED");
    }

    [PostgresFact]
    public async Task Resend_CreatesANewDeliveryRecord_WithoutANewInvoice()
    {
        using var client = await factory.CreateAdminClientAsync();
        var (scenario, invoices) = await BillAsync(client);
        var rent = invoices.Single(i => i.InvoiceCategory == "MonthlyRental");
        await DispatchAsync();

        var resend = await client.PostOkAsync<EmailOutboxSummaryResponse>($"/api/v1/invoices/{rent.Id}/resend");
        await DispatchAsync();

        resend.ResendOfId.Should().NotBeNull();
        var history = await client.GetFromJsonAsync<PagedResult<EmailOutboxSummaryResponse>>($"/api/v1/invoices/{rent.Id}/emails");
        history!.Items.Should().HaveCount(2).And.OnlyContain(e => e.Status == "Sent");
        var all = await client.GetFromJsonAsync<PagedResult<InvoiceSummaryResponse>>($"/api/v1/invoices?hotelId={scenario.Hotel.Id}");
        all!.Items.Should().HaveCount(2, "a resend never creates a new invoice");
    }

    [PostgresFact]
    public async Task CancelledInvoice_IsNeverEmailed()
    {
        using var client = await factory.CreateAdminClientAsync();
        var (_, invoices) = await BillAsync(client);
        var rent = invoices.Single(i => i.InvoiceCategory == "MonthlyRental");

        await client.PostOkAsync<InvoiceDetailResponse>($"/api/v1/invoices/{rent.Id}/cancel", new CancelInvoiceRequest("Raised in error"));
        await DispatchAsync();

        factory.EmailSender.Sent.Should().NotContain(m => m.Subject.Contains(rent.InvoiceNumber));
        (await OutboxForAsync(client, rent.Id)).Status.Should().Be("Cancelled");
    }

    [PostgresFact]
    public async Task Templates_RejectActiveContent_AndPreviewEncodesValues()
    {
        using var client = await factory.CreateAdminClientAsync();
        var template = (await client.GetFromJsonAsync<List<EmailTemplateResponse>>("/api/v1/email-templates"))!.Single(t => t.Code == "InvoiceEmail");

        var script = await client.PutAsJsonAsync("/api/v1/email-templates/InvoiceEmail", new EmailTemplateRequest(template.Name, null,
            template.SubjectTemplate, "<p>Hi</p><script>alert(1)</script>", template.TextBodyTemplate, template.RowVersion));
        script.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var unknown = await client.PutAsJsonAsync("/api/v1/email-templates/InvoiceEmail", new EmailTemplateRequest(template.Name, null,
            "{{Password}}", template.HtmlBodyTemplate, template.TextBodyTemplate, template.RowVersion));
        unknown.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var tenant = TestData.Tenant() with { LegalName = "A & B <Retail> Pvt Ltd", DisplayName = "A & B <Retail> Pvt Ltd" };
        var (_, invoices) = await BillAsync(client, tenant);
        var preview = await client.PostOkAsync<EmailPreviewResponse>("/api/v1/email-templates/InvoiceEmail/preview",
            new EmailTemplatePreviewRequest(invoices.First(i => i.TenantName.StartsWith("A & B", StringComparison.Ordinal)).Id, null));
        preview.HtmlBody.Should().Contain("A &amp; B &lt;Retail&gt; Pvt Ltd").And.NotContain("<Retail>");
    }

    [PostgresFact]
    public async Task EmailSettings_NeverExposeTheSecret_AndTestEmailIsDelivered()
    {
        using var client = await factory.CreateAdminClientAsync();
        await ResetMailboxAsync();

        var json = await client.GetStringAsync("/api/v1/email-settings");
        json.Should().Contain("\"passwordConfigured\":true").And.NotContainEquivalentOf("\"password\":");

        var result = await client.PostOkAsync<EmailTestResult>("/api/v1/email-settings/test-email", new TestEmailRequest("admin@hotel.test"));
        result.Succeeded.Should().BeTrue();
        factory.EmailSender.Sent.Should().Contain(m => m.To == "admin@hotel.test" && m.Subject.Contains("test email"));
    }

    [PostgresFact]
    public async Task ForgotPassword_DoesNotRevealAccounts_AndTheEmailedTokenResetsThePassword()
    {
        using var admin = await factory.CreateAdminClientAsync();
        await ResetMailboxAsync();
        var email = $"reset-{Guid.NewGuid():N}@test.local";
        await admin.PostCreatedAsync<UserResponse>("/api/v1/users", new CreateUserRequest(email, "Reset User", ["AccountsUser"], "Temporary-Pass#2026"));
        using var anonymous = factory.CreateApiClient();

        (await anonymous.PostAsJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest("nobody@test.local")))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await anonymous.PostAsJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest(email)))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);

        factory.EmailSender.Sent.Should().NotContain(m => m.To == "nobody@test.local");
        var message = factory.EmailSender.Sent.Single(m => m.To == email);
        var link = ResetLink().Match(message.TextBody);
        link.Success.Should().BeTrue();
        var token = Uri.UnescapeDataString(link.Groups["token"].Value);

        (await anonymous.PostAsJsonAsync("/api/v1/auth/reset-password", new ResetPasswordRequest(email, token, "Brand-New-Pass#2026")))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        var login = await anonymous.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "Brand-New-Pass#2026"));
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        (await login.Content.ReadFromJsonAsync<AuthResponse>())!.User.MustChangePassword.Should().BeFalse();

        (await anonymous.PostAsJsonAsync("/api/v1/auth/reset-password", new ResetPasswordRequest(email, token, "Another-Pass#2026x")))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, "a reset token is single-use");
    }

    [PostgresFact]
    public async Task ElectricityReminder_EmailsTheHotel_WhenEntriesArePending()
    {
        using var client = await factory.CreateAdminClientAsync();
        await ResetMailboxAsync();
        var scenario = await CreateAsync(client, withElectricity: true);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HotelRentalDbContext>();
            await db.SchedulerConfigurations.ExecuteUpdateAsync(s => s.SetProperty(c => c.NextRunAt, new DateTimeOffset(2099, 1, 1, 0, 0, 0, TimeSpan.Zero)));
            await db.SchedulerConfigurations.Where(c => c.JobName == JobNames.ElectricityEntryReminder)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.NextRunAt, new DateTimeOffset(2026, 10, 31, 4, 30, 0, TimeSpan.Zero)));
        }

        await factory.Services.GetRequiredService<SchedulerEngine>()
            .RunDueJobsAsync(new DateTimeOffset(2026, 10, 31, 4, 31, 0, TimeSpan.Zero), CancellationToken.None);
        await DispatchAsync();

        factory.EmailSender.Sent.Should().Contain(m => m.To == "accounts@grandpalace.example" &&
                                                       m.Subject.Contains("electricity") && m.Subject.Contains(scenario.Hotel.DisplayName) &&
                                                       m.TextBody.Contains(scenario.Agreement.AgreementNumber));
    }

    private async Task<(BillingScenario Scenario, List<InvoiceSummaryResponse> Invoices)> BillAsync(HttpClient client,
        HotelRental.Contracts.Tenants.TenantRequest? tenant = null)
    {
        await ResetMailboxAsync();
        var scenario = await CreateAsync(client);
        if (tenant is not null)
        {
            var custom = await client.CreateTenantAsync(tenant);
            var agreement = await client.CreateAgreementAsync(TestData.Agreement(scenario.Hotel.Id, custom.Id, $"X-{Guid.NewGuid():N}"[..8]));
            await AddConfigAsync(client, agreement, scenario.ChargeTypes["RENT"].Id, fixedAmount: 1000);
        }

        await client.PostOkAsync<ExecutionResponse>("/api/v1/scheduler/run",
            new BillingRunRequest { BillingYear = Year, BillingMonth = Month, HotelId = scenario.Hotel.Id });
        var invoices = await client.GetFromJsonAsync<PagedResult<InvoiceSummaryResponse>>($"/api/v1/invoices?hotelId={scenario.Hotel.Id}&pageSize=100");
        return (scenario, invoices!.Items.ToList());
    }

    private static async Task<EmailOutboxSummaryResponse> OutboxForAsync(HttpClient client, Guid invoiceId) =>
        (await client.GetFromJsonAsync<PagedResult<EmailOutboxSummaryResponse>>($"/api/v1/invoices/{invoiceId}/emails"))!.Items.First();

    /// <summary>Tests in a class run sequentially; drain mail queued by earlier tests so assertions only see this test's messages.</summary>
    private async Task ResetMailboxAsync()
    {
        await DispatchAsync();
        factory.EmailSender.Reset();
    }

    private Task DispatchAsync() => factory.WithScopeAsync(sp => sp.GetRequiredService<IEmailDispatcher>().DispatchDueAsync(200, "Test", default));

    private Task DispatchOneAsync(Guid id) =>
        factory.WithScopeAsync(async sp =>
        {
            await sp.GetRequiredService<IEmailDispatcher>().DispatchOneAsync(id, "Test", default);
            return true;
        });

    [GeneratedRegex(@"token=(?<token>[^\s&]+)")]
    private static partial Regex ResetLink();
}
