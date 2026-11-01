namespace HotelRental.Contracts.Settings;

public sealed record SettingResponse(string Key, string Value, string? Description, IReadOnlyList<string>? AllowedValues, DateTimeOffset? UpdatedAt, string? UpdatedBy);

public sealed record UpdateSettingRequest(string Value);
