using System.Text.RegularExpressions;

namespace HotelRental.Domain.Validation;

/// <summary>Format and checksum validation for Indian business identifiers.</summary>
public static partial class IndianIdentifiers
{
    private const string GstinCharacters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    // GST state codes 01-38 plus 97 (Other Territory) and 99 (Centre Jurisdiction).
    private static readonly HashSet<string> StateCodes =
        [.. Enumerable.Range(1, 38).Select(code => code.ToString("00")), "97", "99"];

    public static bool IsValidStateCode(string? value) => value is not null && StateCodes.Contains(value);

    public static bool IsValidGstin(string? value)
    {
        if (value is null || !GstinPattern().IsMatch(value) || !IsValidStateCode(value[..2]))
        {
            return false;
        }

        return GstinCheckCharacter(value) == value[14];
    }

    public static char GstinCheckCharacter(string gstin)
    {
        var sum = 0;
        for (var index = 0; index < 14; index++)
        {
            var product = GstinCharacters.IndexOf(gstin[index]) * (index % 2 == 0 ? 1 : 2);
            sum += product / 36 + product % 36;
        }

        return GstinCharacters[(36 - sum % 36) % 36];
    }

    public static string GstinStateCode(string gstin) => gstin[..2];

    public static string GstinPan(string gstin) => gstin[2..12];

    public static bool IsValidPan(string? value) => value is not null && PanPattern().IsMatch(value);

    public static bool IsValidIfsc(string? value) => value is not null && IfscPattern().IsMatch(value);

    public static bool IsValidUpiId(string? value) => value is not null && UpiPattern().IsMatch(value);

    public static bool IsValidPinCode(string? value) => value is not null && PinPattern().IsMatch(value);

    public static bool IsValidCin(string? value) => value is not null && CinPattern().IsMatch(value);

    public static bool IsValidPhone(string? value) => value is not null && PhonePattern().IsMatch(value);

    public static bool IsValidBankAccountNumber(string? value) => value is not null && AccountNumberPattern().IsMatch(value);

    [GeneratedRegex("^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$")]
    private static partial Regex GstinPattern();

    [GeneratedRegex("^[A-Z]{5}[0-9]{4}[A-Z]$")]
    private static partial Regex PanPattern();

    [GeneratedRegex("^[A-Z]{4}0[A-Z0-9]{6}$")]
    private static partial Regex IfscPattern();

    [GeneratedRegex("^[A-Za-z0-9._-]{2,256}@[A-Za-z][A-Za-z0-9]{1,64}$")]
    private static partial Regex UpiPattern();

    [GeneratedRegex("^[1-9][0-9]{5}$")]
    private static partial Regex PinPattern();

    [GeneratedRegex("^[LU][0-9]{5}[A-Z]{2}[0-9]{4}[A-Z]{3}[0-9]{6}$")]
    private static partial Regex CinPattern();

    [GeneratedRegex(@"^\+?[0-9][0-9 -]{6,18}[0-9]$")]
    private static partial Regex PhonePattern();

    [GeneratedRegex("^[0-9]{6,18}$")]
    private static partial Regex AccountNumberPattern();
}
