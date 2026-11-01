using System.Globalization;
using System.Text;

namespace HotelRental.Domain.Payments;

public static class UpiPaymentUri
{
    /// <summary>Builds a UPI deep link; every value is percent-encoded.</summary>
    public static string Build(string upiId, string payeeName, decimal amount, string transactionNote, string currency = "INR")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(upiId);
        ArgumentException.ThrowIfNullOrWhiteSpace(payeeName);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        var builder = new StringBuilder("upi://pay");
        builder.Append("?pa=").Append(Uri.EscapeDataString(upiId.Trim()));
        builder.Append("&pn=").Append(Uri.EscapeDataString(payeeName.Trim()));
        builder.Append("&am=").Append(Uri.EscapeDataString(decimal.Round(amount, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture)));
        builder.Append("&cu=").Append(Uri.EscapeDataString(currency));
        builder.Append("&tn=").Append(Uri.EscapeDataString(transactionNote.Trim()));
        return builder.ToString();
    }
}
