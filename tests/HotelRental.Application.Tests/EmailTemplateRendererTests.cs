using FluentAssertions;
using HotelRental.Application.Email;
using HotelRental.Domain.Email;

namespace HotelRental.Application.Tests;

public sealed class EmailTemplateRendererTests
{
    [Fact]
    public void Render_EncodesValuesInHtml_ButNotInTextOrSubject()
    {
        var values = new Dictionary<string, string> { ["TenantName"] = "A & B <Retail>" };

        var rendered = EmailTemplateRenderer.Render("Hello {{TenantName}}", "<p>Dear {{ TenantName }}</p>", "Dear {{TenantName}}", values);

        rendered.HtmlBody.Should().Be("<p>Dear A &amp; B &lt;Retail&gt;</p>");
        rendered.TextBody.Should().Be("Dear A & B <Retail>");
        rendered.Subject.Should().Be("Hello A & B <Retail>");
    }

    [Fact]
    public void Render_StripsLineBreaksFromSubjects_ToPreventHeaderInjection()
    {
        var values = new Dictionary<string, string> { ["InvoiceNumber"] = "RENT/1\r\nBcc: attacker@example.com" };

        EmailTemplateRenderer.Render("Invoice {{InvoiceNumber}}", string.Empty, string.Empty, values).Subject
            .Should().Be("Invoice RENT/1 Bcc: attacker@example.com").And.NotContain("\n");
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<a href=\"javascript:alert(1)\">x</a>")]
    [InlineData("<img src=x onerror=alert(1)>")]
    [InlineData("<iframe src=//evil></iframe>")]
    public void ActiveContent_IsDetected(string html) => EmailTemplateRenderer.ContainsActiveContent(html).Should().BeTrue();

    [Fact]
    public void UnknownPlaceholders_AreReported() =>
        EmailTemplateRenderer.UnknownPlaceholders(EmailTemplateCodes.Invoice, "{{InvoiceNumber}} {{SmtpPassword}}").Should().Equal("SmtpPassword");

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 8)]
    [InlineData(10, 360)]
    public void RetryDelay_GrowsExponentially_AndIsCapped(int attempt, int expectedMinutes) =>
        EmailOutbox.RetryDelay(attempt).Should().Be(TimeSpan.FromMinutes(expectedMinutes));
}
