namespace HotelRental.Application.Common;

public static class HotelClock
{
    public static DateOnly Today(string timeZoneId, TimeProvider timeProvider) =>
        DateOnly.FromDateTime(Now(timeZoneId, timeProvider).DateTime);

    public static DateTimeOffset Now(string timeZoneId, TimeProvider timeProvider) =>
        TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), Find(timeZoneId));

    public static TimeZoneInfo Find(string timeZoneId) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var zone) ? zone : TimeZoneInfo.Utc;
}
