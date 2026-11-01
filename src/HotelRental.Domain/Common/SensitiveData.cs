namespace HotelRental.Domain.Common;

/// <summary>Marks a property whose value must be masked in audit payloads and logs.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SensitiveDataAttribute : Attribute
{
    public int VisibleTrailingCharacters { get; init; }
}

public static class Masking
{
    public static string? Mask(string? value, int visibleTrailingCharacters = 0)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        if (visibleTrailingCharacters <= 0 || value.Length <= visibleTrailingCharacters)
        {
            return "***";
        }

        return new string('*', value.Length - visibleTrailingCharacters) + value[^visibleTrailingCharacters..];
    }
}
