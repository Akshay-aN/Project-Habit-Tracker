using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Tests.Infrastructure;

namespace HabitTracker.Api.Tests;

/// <summary>
/// Runs testdata/progress-cases.json, the same cases as the web app's stats.test.ts,
/// so the C# rules and the TypeScript rules can't drift apart.
/// </summary>
public class ProgressSharedCaseTests
{
    public sealed record CaseHabit(string Id, int[] Days);

    public sealed record Case(
        string Name, string Today, CaseHabit[] Habits, string[] Checks,
        Dictionary<string, int[]> Streaks, int[] PerfectStreak, string[] Earned, Dictionary<string, double>? Progress);

    private sealed record CaseFile(Case[] Cases);

    private static readonly Case[] All = Load();

    private static Case[] Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "testdata", "progress-cases.json");
        var file = JsonSerializer.Deserialize<CaseFile>(File.ReadAllText(path), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return file!.Cases;
    }

    public static TheoryData<string> Names() => [.. All.Select(c => c.Name)];

    [Theory]
    [MemberData(nameof(Names))]
    public void Matches_the_shared_case(string name)
    {
        var c = All.Single(x => x.Name == name);
        var today = DateOnly.Parse(c.Today);
        var habits = c.Habits.Select(h => new ProgressHabit(h.Id, WeekSchedule.FromDays(h.Days))).ToList();
        var byHabit = Progress.ByHabit(c.Checks.Select(k =>
        {
            var parts = k.Split('|');
            return (parts[0], DateOnly.Parse(parts[1]));
        }));

        foreach (var (id, expected) in c.Streaks)
        {
            var s = Progress.StreakOf(byHabit.GetValueOrDefault(id) ?? [], today);
            Assert.Equal(expected, new[] { s.Current, s.Best });
        }

        var perfect = Progress.StreakOf(Progress.PerfectDays(habits, byHabit), today);
        Assert.Equal(c.PerfectStreak, new[] { perfect.Current, perfect.Best });

        var badges = Progress.Badges(habits, byHabit, c.Checks.Length, today);
        Assert.Equal(c.Earned.Order(StringComparer.Ordinal), badges.Where(b => b.Earned).Select(b => b.Id).Order(StringComparer.Ordinal));
        foreach (var (id, expected) in c.Progress ?? [])
            Assert.Equal(expected, badges.Single(b => b.Id == id).Progress, 9);
    }

    [Fact]
    public void Every_habit_gets_all_seven_streak_badges()
    {
        var badges = Progress.Badges([new ProgressHabit("a", WeekSchedule.EveryDay)], Progress.ByHabit([]), 0, new DateOnly(2026, 12, 22));
        Assert.Equal(
            ["first-check", "checks-50", "checks-100", "checks-500", "perfect-day", "perfect-week", "perfect-month",
             "streak-a-3", "streak-a-7", "streak-a-14", "streak-a-21", "streak-a-30", "streak-a-60", "streak-a-100"],
            badges.Select(b => b.Id));
    }

    [Theory]
    [InlineData(1, 2026, 12, 4)]   // Mondays in December 2026
    [InlineData(127, 2026, 2, 28)] // every day in February 2026
    [InlineData(127, 2028, 2, 29)] // leap year
    public void Goal_is_the_scheduled_days_in_the_month(byte days, int year, int month, int expected)
    {
        var mask = days == 1 ? WeekSchedule.FromDays([1]) : days;
        Assert.Equal(expected, Progress.GoalFor(mask, year, month));
    }
}

public class ProgressApiTests
{
    // The factory's clock starts at Tuesday 2026-12-22 10:00 UTC.

    [Fact]
    public async Task Progress_reports_streaks_and_badges_for_the_users_today()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");
        await c.PutAsJsonAsync("/api/settings/time-zone", new { timeZone = "Asia/Kolkata" });
        await c.PostAsJsonAsync("/api/habits", new { id = "read", name = "Read" });
        await c.PostAsJsonAsync("/api/habits", new { id = "gym", name = "Gym", days = new[] { 1, 3, 5 } });
        foreach (var d in new[] { "2026-12-20", "2026-12-21", "2026-12-22" })
            await c.TickAsync("read", d);
        await c.TickAsync("gym", "2026-12-21");

        var p = (await c.GetFromJsonAsync<ProgressDto>("/api/progress"))!;

        Assert.Equal("2026-12-22", p.Today);
        Assert.Equal(4, p.TotalTicks);
        Assert.Equal(1, p.PerfectDays); // only the 21st has both habits
        Assert.Equal(new StreakDto(1, 1), p.PerfectStreak); // today isn't over, so it counts from yesterday
        Assert.Equal([new HabitStreakDto("read", 3, 3), new HabitStreakDto("gym", 1, 1)], p.Habits);

        var earned = p.Badges.Where(b => b.Earned).Select(b => b.Id).ToList();
        Assert.Equal(["first-check", "perfect-day", "streak-read-3"], earned);
        Assert.Equal(14 + 7, p.Badges.Count); // 7 global + 7 per habit
    }

    [Fact]
    public async Task Archived_habits_keep_their_ticks_in_the_total_but_lose_their_badges()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");
        await c.PostAsJsonAsync("/api/habits", new { id = "old", name = "Old" });
        foreach (var d in new[] { "2026-12-01", "2026-12-02", "2026-12-03" })
            await c.TickAsync("old", d);
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync("/api/habits/old")).StatusCode);

        var p = (await c.GetFromJsonAsync<ProgressDto>("/api/progress"))!;

        Assert.Equal(3, p.TotalTicks);
        Assert.Empty(p.Habits);
        Assert.DoesNotContain(p.Badges, b => b.Group == "old");
        Assert.Equal(["first-check"], p.Badges.Where(b => b.Earned).Select(b => b.Id));
    }

    [Fact]
    public async Task Progress_only_sees_the_users_own_ticks()
    {
        using var api = new ApiFactory();
        var alice = await api.ClientFor("alice");
        await alice.PostAsJsonAsync("/api/habits", new { id = "a", name = "A" });
        await alice.TickAsync("a", "2026-12-21");
        var bob = await api.ClientFor("bob");

        var p = (await bob.GetFromJsonAsync<ProgressDto>("/api/progress"))!;

        Assert.Equal(0, p.TotalTicks);
        Assert.Empty(p.Habits);
    }

    [Fact]
    public async Task Progress_needs_a_signed_in_user()
    {
        using var api = new ApiFactory();
        var c = await api.AnonymousClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/progress")).StatusCode);
    }
}
