using System.Net;
using System.Net.Http.Json;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Tests.Infrastructure;

namespace HabitTracker.Api.Tests;

public class StatsRuleTests
{
    private static readonly DateOnly Today = new(2026, 12, 22); // a Tuesday
    private static DateOnly D(string s) => DateOnly.Parse(s);
    private static HashSet<DateOnly> Ticks(params string[] days) => days.Select(D).ToHashSet();

    [Fact]
    public void Completion_counts_ticks_on_scheduled_days_up_to_today()
    {
        var mwf = new StatsHabit("gym", WeekSchedule.FromDays([1, 3, 5]), D("2026-12-01"));
        // Thursday the 10th isn't scheduled, so that tick doesn't count.
        var t = Stats.TallyOf(mwf, Ticks("2026-12-07", "2026-12-09", "2026-12-10"), D("2026-12-01"), D("2026-12-31"), Today);

        Assert.Equal(new Tally(2, 9), t); // Mon/Wed/Fri from the 1st to the 22nd: 9 days
        Assert.Equal(2.0 / 9, t.Completion);
    }

    [Fact]
    public void A_habit_counts_from_its_start()
    {
        var daily = new StatsHabit("read", WeekSchedule.EveryDay, D("2026-12-15"));
        Assert.Equal(new Tally(0, 8), Stats.TallyOf(daily, Ticks(), D("2026-12-01"), D("2026-12-31"), Today));
    }

    [Fact]
    public void Completion_is_null_when_nothing_was_scheduled()
    {
        Assert.Null(new Tally(0, 0).Completion);
    }

    [Theory]
    [InlineData("2026-12-21", "2026-12-21")] // Monday
    [InlineData("2026-12-22", "2026-12-21")] // Tuesday
    [InlineData("2026-12-27", "2026-12-21")] // Sunday ends the week
    [InlineData("2027-01-01", "2026-12-28")] // across the new year
    public void Weeks_start_on_Monday(string date, string monday)
    {
        Assert.Equal(D(monday), Stats.WeekStart(D(date)));
    }

    [Fact]
    public void Last_weeks_end_with_this_week()
    {
        Assert.Equal(
            [(D("2026-12-07"), D("2026-12-13")), (D("2026-12-14"), D("2026-12-20")), (D("2026-12-21"), D("2026-12-27"))],
            Stats.LastWeeks(Today, 3));
    }

    [Fact]
    public void Last_months_end_with_this_month_across_the_year()
    {
        Assert.Equal(
            [(D("2025-11-01"), D("2025-11-30")), (D("2025-12-01"), D("2025-12-31")), (D("2026-01-01"), D("2026-01-31"))],
            Stats.LastMonths(D("2026-01-15"), 3));
    }

    [Fact]
    public void Start_is_the_creation_day_or_an_earlier_first_tick()
    {
        Assert.Equal(D("2026-12-01"), Stats.StartOf(Today, Ticks("2026-12-01", "2026-12-21")));
        Assert.Equal(Today, Stats.StartOf(Today, Ticks()));
        Assert.Equal(Today, Stats.StartOf(Today, Ticks("2026-12-22")));
    }

    [Fact]
    public void Creation_date_follows_the_users_time_zone()
    {
        var lateEvening = DateTimeOffset.Parse("2026-12-21T20:00:00Z");
        Assert.Equal(D("2026-12-22"), UserClock.DateOf(lateEvening, "Asia/Kolkata")); // 01:30 the next day
        Assert.Equal(D("2026-12-21"), UserClock.DateOf(lateEvening, null));
    }
}

public class StatsApiTests
{
    // The factory's clock starts at Tuesday 2026-12-22 10:00 UTC, so habits are created on the 22nd.

    private static async Task<HttpClient> AliceAsync(ApiFactory api)
    {
        var c = await api.ClientFor("alice");
        await c.PutAsJsonAsync("/api/settings/time-zone", new { timeZone = "Europe/London" });
        await c.PostAsJsonAsync("/api/habits", new { id = "read", name = "Read" });
        await c.PostAsJsonAsync("/api/habits", new { id = "gym", name = "Gym", days = new[] { 1, 3, 5 } });
        return c;
    }

    [Fact]
    public async Task Stats_report_completion_and_trends()
    {
        using var api = new ApiFactory();
        var c = await AliceAsync(api);
        foreach (var d in new[] { "2026-12-20", "2026-12-21", "2026-12-22" })
            await c.TickAsync("read", d); // older than the habit: it now counts from the 20th
        await c.TickAsync("gym", "2026-12-22"); // a Tuesday, not scheduled for gym

        var s = (await c.GetFromJsonAsync<StatsDto>("/api/stats?weeks=2&months=2"))!;

        Assert.Equal("2026-12-22", s.Today);
        Assert.Equal(new TallyDto(3, 3, 1), s.AllTime);

        var read = s.Habits.Single(h => h.Id == "read");
        Assert.Equal("2026-12-20", read.Start);
        Assert.Equal(new TallyDto(3, 3, 1), read.AllTime);
        Assert.Equal(new TallyDto(3, 3, 1), read.ThisMonth);
        Assert.Equal((3, 3), (read.CurrentStreak, read.BestStreak));

        var gym = s.Habits.Single(h => h.Id == "gym");
        Assert.Equal(new TallyDto(0, 0, null), gym.AllTime); // created on a Tuesday, nothing scheduled yet

        Assert.Equal([new PeriodDto("2026-12-14", new TallyDto(1, 1, 1)), new PeriodDto("2026-12-21", new TallyDto(2, 2, 1))], s.Weeks);
        Assert.Equal([new PeriodDto("2026-11", new TallyDto(0, 0, null)), new PeriodDto("2026-12", new TallyDto(3, 3, 1))], s.Months);
    }

    [Fact]
    public async Task Missed_scheduled_days_lower_completion()
    {
        using var api = new ApiFactory();
        var c = await AliceAsync(api);
        await c.TickAsync("read", "2026-12-18"); // read counts from the 18th: 5 days, 2 ticked
        await c.TickAsync("read", "2026-12-21");

        var s = (await c.GetFromJsonAsync<StatsDto>("/api/stats"))!;

        Assert.Equal(new TallyDto(2, 5, 0.4), s.Habits.Single(h => h.Id == "read").AllTime);
        Assert.Equal(12, s.Weeks.Count);
        Assert.Equal(12, s.Months.Count);
    }

    [Fact]
    public async Task Deleted_habits_are_left_out()
    {
        using var api = new ApiFactory();
        var c = await AliceAsync(api);
        await c.TickAsync("gym", "2026-12-21");
        await c.DeleteAsync("/api/habits/gym");

        var s = (await c.GetFromJsonAsync<StatsDto>("/api/stats"))!;

        Assert.Equal(["read"], s.Habits.Select(h => h.Id));
    }

    [Theory]
    [InlineData("weeks=0")]
    [InlineData("months=53")]
    public async Task Period_counts_are_limited(string query)
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");
        Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync($"/api/stats?{query}")).StatusCode);
    }

    [Fact]
    public async Task Stats_need_a_signed_in_user()
    {
        using var api = new ApiFactory();
        var c = await api.AnonymousClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/stats")).StatusCode);
    }
}
