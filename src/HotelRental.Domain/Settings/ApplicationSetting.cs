using HotelRental.Domain.Common;

namespace HotelRental.Domain.Settings;

public sealed class ApplicationSetting : AuditableEntity
{
    public required string Key { get; set; }
    public required string Value { get; set; }
    public string? Description { get; set; }
}

public enum MissingElectricityPolicy
{
    /// <summary>Skip only the electricity invoice, generate the others, and flag the gap.</summary>
    SkipElectricityOnly,

    /// <summary>Hold every invoice for the tenant until the entry is completed.</summary>
    HoldTenant,
}

public static class SettingKeys
{
    public const string MissingElectricityPolicy = "Billing.MissingElectricityPolicy";
    public const string RequireElectricityApproval = "Billing.RequireElectricityApproval";
    public const string AutoQueueEmails = "Billing.AutoQueueEmails";
    public const string RequireInvoiceApproval = "Billing.RequireInvoiceApproval";
    public const string ElectricityReminderEmails = "Electricity.ReminderRecipients";
    public const string MaxAttachmentBytes = "Email.MaxAttachmentBytes";
}
