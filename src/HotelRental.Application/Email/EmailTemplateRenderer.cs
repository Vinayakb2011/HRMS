using System.Net;
using System.Text.RegularExpressions;
using FluentValidation;
using HotelRental.Contracts.Email;
using HotelRental.Domain.Email;

namespace HotelRental.Application.Email;

public sealed record RenderedEmail(string Subject, string HtmlBody, string TextBody);

public static partial class EmailTemplateRenderer
{
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Placeholders = new Dictionary<string, IReadOnlyList<string>>
    {
        [EmailTemplateCodes.Invoice] =
        [
            "TenantName", "BillingMonth", "InvoiceCategory", "InvoiceNumber", "InvoiceDate", "DueDate", "TotalAmount", "AmountInWords",
            "HotelName", "HotelLegalName", "HotelPhone", "HotelEmail", "HotelAddress", "PaymentGuidance", "UpiId",
        ],
        [EmailTemplateCodes.PasswordReset] = ["UserName", "ResetLink", "ExpiryHours"],
        [EmailTemplateCodes.Test] = ["SentAt", "MachineName"],
    };

    /// <summary>Replaces {{Name}} placeholders. Values are HTML-encoded in the HTML body; subjects lose line breaks.</summary>
    public static RenderedEmail Render(string subject, string html, string text, IReadOnlyDictionary<string, string> values) =>
        new(
            NewLines().Replace(Replace(subject, values, encode: false), " ").Trim(),
            Replace(html, values, encode: true),
            Replace(text, values, encode: false));

    public static IEnumerable<string> UnknownPlaceholders(string code, params string[] templates)
    {
        var allowed = Placeholders.TryGetValue(code, out var names) ? names : [];
        return templates.SelectMany(t => PlaceholderPattern().Matches(t).Select(m => m.Groups[1].Value))
            .Where(name => !allowed.Contains(name))
            .Distinct();
    }

    public static bool ContainsActiveContent(string html) => ActiveContent().IsMatch(html);

    private static string Replace(string template, IReadOnlyDictionary<string, string> values, bool encode) =>
        PlaceholderPattern().Replace(template, match =>
        {
            var value = values.TryGetValue(match.Groups[1].Value, out var found) ? found : string.Empty;
            return encode ? WebUtility.HtmlEncode(value).Replace("\n", "<br>") : value;
        });

    [GeneratedRegex(@"\{\{\s*([A-Za-z]+)\s*\}\}")]
    private static partial Regex PlaceholderPattern();

    [GeneratedRegex(@"[\r\n]+")]
    private static partial Regex NewLines();

    [GeneratedRegex(@"<\s*(script|iframe|object|embed|form)\b|javascript:|\son\w+\s*=", RegexOptions.IgnoreCase)]
    private static partial Regex ActiveContent();
}

public sealed class EmailTemplateRequestValidator : AbstractValidator<EmailTemplateRequest>
{
    public EmailTemplateRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.SubjectTemplate).NotEmpty().MaximumLength(300);
        RuleFor(x => x.HtmlBodyTemplate).NotEmpty().MaximumLength(20000)
            .Must(html => !EmailTemplateRenderer.ContainsActiveContent(html))
            .WithMessage("Templates cannot contain scripts, frames, forms, event handlers or javascript: links.");
        RuleFor(x => x.TextBodyTemplate).NotEmpty().MaximumLength(10000);
    }
}

public sealed class TestEmailRequestValidator : AbstractValidator<TestEmailRequest>
{
    public TestEmailRequestValidator() => RuleFor(x => x.To).NotEmpty().EmailAddress().MaximumLength(256);
}

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator() => RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(256);
    }
}

public static class DefaultEmailTemplates
{
    public static IReadOnlyList<EmailTemplate> All =>
    [
        new()
        {
            Code = EmailTemplateCodes.Invoice,
            Name = "Invoice email",
            Description = "Sent with every invoice PDF.",
            SubjectTemplate = "Invoice {{InvoiceNumber}} for {{BillingMonth}} - {{HotelName}}",
            HtmlBodyTemplate = """
                <div style="font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#1b2430">
                <p>Dear {{TenantName}},</p>
                <p>Please find attached your <strong>{{InvoiceCategory}}</strong> for <strong>{{BillingMonth}}</strong>.</p>
                <table style="border-collapse:collapse;margin:12px 0">
                <tr><td style="padding:4px 12px 4px 0;color:#5b6b7f">Invoice number</td><td style="padding:4px 0"><strong>{{InvoiceNumber}}</strong></td></tr>
                <tr><td style="padding:4px 12px 4px 0;color:#5b6b7f">Invoice date</td><td style="padding:4px 0">{{InvoiceDate}}</td></tr>
                <tr><td style="padding:4px 12px 4px 0;color:#5b6b7f">Due date</td><td style="padding:4px 0"><strong>{{DueDate}}</strong></td></tr>
                <tr><td style="padding:4px 12px 4px 0;color:#5b6b7f">Total amount</td><td style="padding:4px 0"><strong>{{TotalAmount}}</strong></td></tr>
                </table>
                <p>{{PaymentGuidance}}</p>
                <p>The invoice PDF is attached to this email.</p>
                <p>For any questions, contact us at {{HotelPhone}} or {{HotelEmail}}.</p>
                <p>Regards,<br>{{HotelLegalName}}<br><span style="color:#5b6b7f">{{HotelAddress}}</span></p>
                </div>
                """,
            TextBodyTemplate = """
                Dear {{TenantName}},

                Please find attached your {{InvoiceCategory}} for {{BillingMonth}}.

                Invoice number: {{InvoiceNumber}}
                Invoice date:   {{InvoiceDate}}
                Due date:       {{DueDate}}
                Total amount:   {{TotalAmount}}

                {{PaymentGuidance}}

                The invoice PDF is attached to this email.
                For any questions, contact us at {{HotelPhone}} or {{HotelEmail}}.

                Regards,
                {{HotelLegalName}}
                {{HotelAddress}}
                """,
        },
        new()
        {
            Code = EmailTemplateCodes.PasswordReset,
            Name = "Password reset",
            Description = "Sent when a user requests a password reset.",
            SubjectTemplate = "Reset your Hotel Rental Invoice Management password",
            HtmlBodyTemplate = """
                <div style="font-family:Segoe UI,Arial,sans-serif;font-size:14px">
                <p>Hello {{UserName}},</p>
                <p>A password reset was requested for your account. Open the link below within {{ExpiryHours}} hours to choose a new password:</p>
                <p><a href="{{ResetLink}}">Reset password</a></p>
                <p>If you did not request this, ignore this email; your password will not change.</p>
                </div>
                """,
            TextBodyTemplate = """
                Hello {{UserName}},

                A password reset was requested for your account. Open this link within {{ExpiryHours}} hours to choose a new password:
                {{ResetLink}}

                If you did not request this, ignore this email; your password will not change.
                """,
        },
        new()
        {
            Code = EmailTemplateCodes.Test,
            Name = "Test email",
            Description = "Sent from the email settings screen to verify delivery.",
            SubjectTemplate = "Hotel Rental Invoice Management - test email",
            HtmlBodyTemplate = "<p>This is a test email sent at {{SentAt}} from {{MachineName}}. Email delivery is working.</p>",
            TextBodyTemplate = "This is a test email sent at {{SentAt}} from {{MachineName}}. Email delivery is working.",
        },
    ];
}
