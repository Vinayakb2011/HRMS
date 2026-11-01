using System.Net.Mail;
using HotelRental.Application.Abstractions;
using HotelRental.Contracts.Settings;
using HotelRental.Domain.Common;
using HotelRental.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Settings;

public sealed record SettingDefinition(string Key, string DefaultValue, string Description, IReadOnlyList<string>? AllowedValues, Func<string, bool> IsValid);

public static class SettingDefinitions
{
    private static readonly string[] Booleans = ["true", "false"];

    public static readonly IReadOnlyList<SettingDefinition> All =
    [
        new(SettingKeys.MissingElectricityPolicy, nameof(MissingElectricityPolicy.SkipElectricityOnly),
            "When an electricity entry is missing at billing time: skip only the electricity invoice, or hold every invoice for that tenant.",
            Enum.GetNames<MissingElectricityPolicy>(), value => Enum.TryParse<MissingElectricityPolicy>(value, false, out _)),
        new(SettingKeys.RequireElectricityApproval, "true",
            "Only approved electricity entries are invoiced. When false, entered amounts are approved automatically.",
            Booleans, value => Booleans.Contains(value)),
        new(SettingKeys.AutoQueueEmails, "true",
            "Queue invoice emails automatically after generation.", Booleans, value => Booleans.Contains(value)),
        new(SettingKeys.RequireInvoiceApproval, "false",
            "Generated invoices wait for approval before emails are queued.", Booleans, value => Booleans.Contains(value)),
        new(SettingKeys.ElectricityReminderEmails, string.Empty,
            "Semicolon-separated recipients of the month-end electricity reminder. Empty uses each hotel's email address.",
            null, value => value.Length <= 1000 && value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .All(address => MailAddress.TryCreate(address, out _))),
        new(SettingKeys.MaxAttachmentBytes, (10 * 1024 * 1024).ToString(),
            "Largest PDF attachment, in bytes, that will be emailed (1 MB to 25 MB).",
            null, value => int.TryParse(value, out var bytes) && bytes is >= 1024 * 1024 and <= 25 * 1024 * 1024),
    ];

    public static SettingDefinition Get(string key) =>
        All.FirstOrDefault(d => d.Key == key) ?? throw new NotFoundException("Setting", key);
}

public interface ISettingsService
{
    Task<IReadOnlyList<SettingResponse>> ListAsync(CancellationToken cancellationToken);
    Task<SettingResponse> UpdateAsync(string key, UpdateSettingRequest request, CancellationToken cancellationToken);
    Task<string> GetAsync(string key, CancellationToken cancellationToken);
    Task<bool> GetBoolAsync(string key, CancellationToken cancellationToken);
    Task<MissingElectricityPolicy> GetMissingElectricityPolicyAsync(CancellationToken cancellationToken);
}

internal sealed class SettingsService(IApplicationDbContext db) : ISettingsService
{
    public async Task<IReadOnlyList<SettingResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var stored = await db.ApplicationSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, cancellationToken);
        return SettingDefinitions.All.Select(definition => stored.TryGetValue(definition.Key, out var setting)
                ? new SettingResponse(definition.Key, setting.Value, definition.Description, definition.AllowedValues,
                    setting.UpdatedAt ?? setting.CreatedAt, setting.UpdatedBy ?? setting.CreatedBy)
                : new SettingResponse(definition.Key, definition.DefaultValue, definition.Description, definition.AllowedValues, null, null))
            .ToList();
    }

    public async Task<SettingResponse> UpdateAsync(string key, UpdateSettingRequest request, CancellationToken cancellationToken)
    {
        var definition = SettingDefinitions.Get(key);
        var value = request.Value.Trim();
        if (!definition.IsValid(value))
        {
            throw new BusinessRuleException(definition.AllowedValues is { } allowed
                ? $"'{value}' is not valid for {key}. Allowed: {string.Join(", ", allowed)}."
                : $"'{value}' is not valid for {key}.");
        }

        var setting = await db.ApplicationSettings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        if (setting is null)
        {
            db.ApplicationSettings.Add(new ApplicationSetting { Key = key, Value = value, Description = definition.Description });
        }
        else
        {
            setting.Value = value;
        }

        await db.SaveChangesAsync(cancellationToken);
        return (await ListAsync(cancellationToken)).Single(s => s.Key == key);
    }

    public async Task<string> GetAsync(string key, CancellationToken cancellationToken) =>
        await db.ApplicationSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.Value).FirstOrDefaultAsync(cancellationToken)
        ?? SettingDefinitions.Get(key).DefaultValue;

    public async Task<bool> GetBoolAsync(string key, CancellationToken cancellationToken) =>
        string.Equals(await GetAsync(key, cancellationToken), "true", StringComparison.OrdinalIgnoreCase);

    public async Task<MissingElectricityPolicy> GetMissingElectricityPolicyAsync(CancellationToken cancellationToken) =>
        Enum.TryParse<MissingElectricityPolicy>(await GetAsync(SettingKeys.MissingElectricityPolicy, cancellationToken), out var policy)
            ? policy
            : MissingElectricityPolicy.SkipElectricityOnly;
}
