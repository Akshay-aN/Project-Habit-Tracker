using HabitTracker.Api.Domain;
using HabitTracker.Api.Tests.Infrastructure;

namespace HabitTracker.Api.Tests;

public class WeekScheduleTests
{
    [Fact]
    public void Days_round_trip_through_the_mask()
    {
        var mask = WeekSchedule.FromDays([1, 3, 5]);
        Assert.Equal([1, 3, 5], WeekSchedule.ToDays(mask));
    }

    [Fact]
    public void Every_day_mask_has_all_seven_days()
    {
        Assert.Equal([0, 1, 2, 3, 4, 5, 6], WeekSchedule.ToDays(WeekSchedule.EveryDay));
    }

    [Fact]
    public void Invalid_day_numbers_are_ignored()
    {
        Assert.Equal([2], WeekSchedule.ToDays(WeekSchedule.FromDays([2, 7, -1])));
    }

    [Theory]
    [InlineData("2026-12-21", true)]  // Monday
    [InlineData("2026-12-22", false)] // Tuesday
    [InlineData("2026-12-27", false)] // Sunday
    public void IsScheduled_checks_the_weekday(string date, bool expected)
    {
        var monWedFri = WeekSchedule.FromDays([1, 3, 5]);
        Assert.Equal(expected, WeekSchedule.IsScheduled(monWedFri, DateOnly.Parse(date)));
    }
}

public class UserClockTests
{
    private static UserClock At(string utc) => new(new FixedTimeProvider(DateTimeOffset.Parse(utc)));

    [Fact]
    public void Today_uses_the_users_time_zone()
    {
        // 20:00 UTC is 01:30 the next day in India.
        Assert.Equal(new DateOnly(2026, 12, 23), At("2026-12-22T20:00:00Z").Today("Asia/Kolkata"));
        // 03:00 UTC is still the previous evening in New York.
        Assert.Equal(new DateOnly(2026, 12, 21), At("2026-12-22T03:00:00Z").Today("America/New_York"));
    }

    [Fact]
    public void Today_without_a_time_zone_is_the_UTC_date()
    {
        Assert.Equal(new DateOnly(2026, 12, 22), At("2026-12-22T20:00:00Z").Today(null));
    }

    [Fact]
    public void Latest_tickable_date_without_a_time_zone_allows_the_earliest_time_zone()
    {
        // 10:00 UTC is already the next day at UTC+14.
        Assert.Equal(new DateOnly(2026, 12, 23), At("2026-12-22T10:00:00Z").LatestTickableDate(null));
        Assert.Equal(new DateOnly(2026, 12, 22), At("2026-12-22T10:00:00Z").LatestTickableDate("Europe/London"));
    }

    [Theory]
    [InlineData("Asia/Kolkata", true)]
    [InlineData("Asia/Calcutta", true)]
    [InlineData("Not/AZone", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValidTimeZone(string? id, bool expected)
    {
        Assert.Equal(expected, UserClock.IsValidTimeZone(id));
    }
}
