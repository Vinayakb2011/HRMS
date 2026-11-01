using HotelRental.Domain.Common;

namespace HotelRental.Domain.Billing;

public static class BillingPeriod
{
    public static (DateOnly Start, DateOnly End) For(int year, int month)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12)
        {
            throw new BusinessRuleException("The billing period must be a valid month between 2000 and 2100.");
        }

        var start = new DateOnly(year, month, 1);
        return (start, start.AddMonths(1).AddDays(-1));
    }

    public static (int Year, int Month) Previous(int year, int month) => month == 1 ? (year - 1, 12) : (year, month - 1);

    /// <summary>Indian financial-year label, e.g. "2026-27" for October 2026 with an April start.</summary>
    public static string FinancialYear(DateOnly date, int startMonth = 4)
    {
        var startYear = date.Month >= startMonth ? date.Year : date.Year - 1;
        return startMonth == 1 ? startYear.ToString() : $"{startYear}-{(startYear + 1) % 100:00}";
    }
}
