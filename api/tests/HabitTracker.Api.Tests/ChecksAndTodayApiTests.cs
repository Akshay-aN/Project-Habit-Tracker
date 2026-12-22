using System.Net;
using System.Net.Http.Json;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Tests.Infrastructure;

namespace HabitTracker.Api.Tests;

public class ChecksAndTodayApiTests
{
    // The factory's clock starts at Tuesday 2026-12-22 10:00 UTC.

    private static async Task<HttpClient> UserWithHabitsAsync(ApiFactory api, string? timeZone = "Europe/London")
    {
        var c = await api.ClientFor("alice");
        if (timeZone is not null)
            Assert.Equal(HttpStatusCode.NoContent,
                (await c.PutAsJsonAsync("/api/settings/time-zone", new { timeZone })).StatusCode);
        await c.PostAsJsonAsync("/api/habits", new { id = "daily", name = "Daily" });
        await c.PostAsJsonAsync("/api/habits", new { id = "mwf", name = "Gym", days = new[] { 1, 3, 5 } });
        return c;
    }

    private static async Task<List<CheckDto>> MonthAsync(HttpClient c, string month) =>
        (await c.GetFromJsonAsync<MonthChecksDto>($"/api/checks?month={month}"))!.Checks;

    [Fact]
    public async Task Tick_and_untick_a_past_date()
    {
        using var api = new ApiFactory();
        var c = await UserWithHabitsAsync(api);

        Assert.Equal(HttpStatusCode.NoContent, (await c.TickAsync("daily", "2026-11-05")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.TickAsync("daily", "2026-11-05")).StatusCode); // idempotent
        Assert.Equal([new CheckDto("daily", "2026-11-05")], await MonthAsync(c, "2026-11"));

        Assert.Equal(HttpStatusCode.NoContent, (await c.TickAsync("daily", "2026-11-05", done: false)).StatusCode);
        Assert.Empty(await MonthAsync(c, "2026-11"));
    }

    [Fact]
    public async Task Future_dates_in_the_users_time_zone_are_rejected()
    {
        using var api = new ApiFactory();
        var c = await UserWithHabitsAsync(api, "Europe/London");

        Assert.Equal(HttpStatusCode.NoContent, (await c.TickAsync("daily", "2026-12-22")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.TickAsync("daily", "2026-12-23")).StatusCode);
    }

    [Fact]
    public async Task A_time_zone_ahead_of_UTC_can_tick_its_own_today()
    {
        using var api = new ApiFactory();
        api.Time.Now = new DateTimeOffset(2026, 12, 22, 20, 0, 0, TimeSpan.Zero); // 01:30 on the 23rd in India
        var c = await UserWithHabitsAsync(api, "Asia/Kolkata");

        Assert.Equal(HttpStatusCode.NoContent, (await c.TickAsync("daily", "2026-12-23")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.TickAsync("daily", "2026-12-24")).StatusCode);
    }

    [Fact]
    public async Task Without_a_time_zone_the_earliest_time_zones_today_is_allowed()
    {
        using var api = new ApiFactory();
        var c = await UserWithHabitsAsync(api, timeZone: null);

        // 10:00 UTC on the 22nd is already the 23rd at UTC+14.
        Assert.Equal(HttpStatusCode.NoContent, (await c.TickAsync("daily", "2026-12-23")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.TickAsync("daily", "2026-12-24")).StatusCode);
    }

    [Fact]
    public async Task Days_a_habit_is_not_scheduled_can_still_be_ticked()
    {
        using var api = new ApiFactory();
        var c = await UserWithHabitsAsync(api);

        // 2026-12-22 is a Tuesday; "mwf" is Mon/Wed/Fri.
        Assert.Equal(HttpStatusCode.NoContent, (await c.TickAsync("mwf", "2026-12-22")).StatusCode);
    }

    [Theory]
    [InlineData("/api/checks/daily/2026-13-01")]
    [InlineData("/api/checks/daily/yesterday")]
    public async Task Bad_dates_are_rejected(string url)
    {
        using var api = new ApiFactory();
        var c = await UserWithHabitsAsync(api);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync(url, new { done = true })).StatusCode);
    }

    [Fact]
    public async Task Month_listing_needs_a_valid_month_and_hides_archived_habits()
    {
        using var api = new ApiFactory();
        var c = await UserWithHabitsAsync(api);
        await c.TickAsync("daily", "2026-12-01");
        await c.TickAsync("mwf", "2026-12-02");
        await c.TickAsync("daily", "2026-11-30");
        await c.DeleteAsync("/api/habits/mwf");

        Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync("/api/checks?month=2026-1")).StatusCode);
        Assert.Equal([new CheckDto("daily", "2026-12-01")], await MonthAsync(c, "2026-12"));

        var withArchived = await c.GetFromJsonAsync<MonthChecksDto>("/api/checks?month=2026-12&includeArchived=true");
        Assert.Equal(2, withArchived!.Checks.Count);
    }

    [Fact]
    public async Task Today_lists_only_habits_scheduled_today_with_done_flags()
    {
        using var api = new ApiFactory();
        var c = await UserWithHabitsAsync(api, "Europe/London");
        await c.TickAsync("daily", "2026-12-22");

        var today = await c.GetFromJsonAsync<TodayDto>("/api/today");

        Assert.Equal("2026-12-22", today!.Date);
        Assert.Equal("Europe/London", today.TimeZone);
        var habit = Assert.Single(today.Habits); // Tuesday: "mwf" is not scheduled
        Assert.Equal(new TodayHabitDto("daily", "", "Daily", true), habit);
    }

    [Fact]
    public async Task Today_follows_the_users_time_zone()
    {
        using var api = new ApiFactory();
        api.Time.Now = new DateTimeOffset(2026, 12, 22, 20, 0, 0, TimeSpan.Zero); // Wednesday 01:30 in India
        var c = await UserWithHabitsAsync(api, "Asia/Kolkata");

        var today = await c.GetFromJsonAsync<TodayDto>("/api/today");

        Assert.Equal("2026-12-23", today!.Date);
        Assert.Equal(["daily", "mwf"], today.Habits.Select(h => h.Id));
    }

    [Fact]
    public async Task Unknown_time_zones_are_rejected()
    {
        using var api = new ApiFactory();
        var res = await (await api.ClientFor("alice")).PutAsJsonAsync("/api/settings/time-zone", new { timeZone = "Mars/Olympus" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
