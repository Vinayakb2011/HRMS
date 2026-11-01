using FluentAssertions;
using HotelRental.Domain.Scheduling;

namespace HotelRental.Domain.Tests;

public sealed class ScheduleCalculationTests
{
    private static readonly DateTimeOffset Oct31Noon = new(2026, 10, 31, 6, 30, 0, TimeSpan.Zero); // 12:00 IST

    [Fact]
    public void Monthly_FirstDayAt0800Ist_IsNextFirstOfMonthInUtc()
    {
        var job = Job(ScheduleType.Monthly, day: 1, time: new TimeOnly(8, 0));

        job.ComputeNext(Oct31Noon).Should().Be(new DateTimeOffset(2026, 11, 1, 2, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Monthly_AfterTodaysRun_MovesToNextMonth()
    {
        var job = Job(ScheduleType.Monthly, day: 1, time: new TimeOnly(8, 0));

        job.ComputeNext(new DateTimeOffset(2026, 11, 1, 2, 30, 0, TimeSpan.Zero))
            .Should().Be(new DateTimeOffset(2026, 12, 1, 2, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Monthly_Day31_ClampsToShortMonths()
    {
        var job = Job(ScheduleType.Monthly, day: 31, time: new TimeOnly(9, 0));

        job.ComputeNext(new DateTimeOffset(2027, 2, 1, 0, 0, 0, TimeSpan.Zero))
            .Should().Be(new DateTimeOffset(2027, 2, 28, 3, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public void LastDayOfMonth_RunsOnTheFinalCalendarDay()
    {
        var job = Job(ScheduleType.LastDayOfMonth, time: new TimeOnly(10, 0));

        job.ComputeNext(new DateTimeOffset(2026, 11, 2, 0, 0, 0, TimeSpan.Zero))
            .Should().Be(new DateTimeOffset(2026, 11, 30, 4, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Daily_RunsLaterTodayOrTomorrow()
    {
        var job = Job(ScheduleType.Daily, time: new TimeOnly(0, 30));

        job.ComputeNext(Oct31Noon).Should().Be(new DateTimeOffset(2026, 10, 31, 19, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Interval_AddsMinutes()
    {
        var job = new SchedulerConfiguration { JobName = "x", DisplayName = "x", ScheduleType = ScheduleType.Interval, IntervalMinutes = 15 };

        job.ComputeNext(Oct31Noon).Should().Be(Oct31Noon.AddMinutes(15));
    }

    [Fact]
    public void PreviousOccurrence_FindsTheMostRecentMonthStart()
    {
        var job = Job(ScheduleType.Monthly, day: 1, time: new TimeOnly(8, 0));

        job.PreviousOccurrence(new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero))
            .Should().Be(new DateTimeOffset(2026, 11, 1, 2, 30, 0, TimeSpan.Zero));
        job.PreviousOccurrence(new DateTimeOffset(2026, 11, 1, 2, 0, 0, TimeSpan.Zero))
            .Should().Be(new DateTimeOffset(2026, 10, 1, 2, 30, 0, TimeSpan.Zero), "08:00 IST on 1 November has not arrived yet");
    }

    private static SchedulerConfiguration Job(ScheduleType type, int? day = null, TimeOnly? time = null) => new()
    {
        JobName = "test",
        DisplayName = "Test",
        ScheduleType = type,
        DayOfMonth = day,
        TimeOfDay = time,
        TimeZoneId = "Asia/Kolkata",
    };
}
