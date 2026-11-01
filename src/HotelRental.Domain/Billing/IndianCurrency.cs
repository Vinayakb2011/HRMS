using System.Globalization;
using System.Text;

namespace HotelRental.Domain.Billing;

public static class IndianCurrency
{
    private static readonly string[] Ones =
    [
        "Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve",
        "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen",
    ];

    private static readonly string[] Tens = ["", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety"];

    /// <summary>Formats with Indian digit grouping, e.g. 826000 -> ₹8,26,000.00.</summary>
    public static string Format(decimal amount, bool includeSymbol = true)
    {
        var rounded = Money.Round(amount);
        var negative = rounded < 0;
        var text = Math.Abs(rounded).ToString("0.00", CultureInfo.InvariantCulture);
        var integer = text[..^3];
        var fraction = text[^2..];

        var grouped = new StringBuilder();
        if (integer.Length > 3)
        {
            var head = integer[..^3];
            for (var index = 0; index < head.Length; index++)
            {
                if (index > 0 && (head.Length - index) % 2 == 0)
                {
                    grouped.Append(',');
                }

                grouped.Append(head[index]);
            }

            grouped.Append(',').Append(integer[^3..]);
        }
        else
        {
            grouped.Append(integer);
        }

        return $"{(negative ? "-" : string.Empty)}{(includeSymbol ? "₹" : string.Empty)}{grouped}.{fraction}";
    }

    /// <summary>e.g. 826000 -> "Indian Rupees Eight Lakh Twenty-Six Thousand Only".</summary>
    public static string ToWords(decimal amount)
    {
        var rounded = Money.Round(Math.Abs(amount));
        var rupees = (long)decimal.Truncate(rounded);
        var paise = (int)((rounded - rupees) * 100);
        var words = $"Indian Rupees {NumberToWords(rupees)}";
        if (paise > 0)
        {
            words += $" and {TwoDigits(paise)} Paise";
        }

        return (amount < 0 ? "Minus " : string.Empty) + words + " Only";
    }

    public static string NumberToWords(long number)
    {
        if (number == 0)
        {
            return Ones[0];
        }

        var parts = new List<string>();
        var crore = number / 10_000_000;
        number %= 10_000_000;
        if (crore > 0)
        {
            parts.Add($"{NumberToWords(crore)} Crore");
        }

        var lakh = number / 100_000;
        number %= 100_000;
        if (lakh > 0)
        {
            parts.Add($"{TwoDigits((int)lakh)} Lakh");
        }

        var thousand = number / 1000;
        number %= 1000;
        if (thousand > 0)
        {
            parts.Add($"{TwoDigits((int)thousand)} Thousand");
        }

        var hundred = number / 100;
        number %= 100;
        if (hundred > 0)
        {
            parts.Add($"{Ones[hundred]} Hundred");
        }

        if (number > 0)
        {
            parts.Add(TwoDigits((int)number));
        }

        return string.Join(' ', parts);
    }

    private static string TwoDigits(int number) =>
        number < 20 ? Ones[number] : Tens[number / 10] + (number % 10 > 0 ? "-" + Ones[number % 10] : string.Empty);
}
