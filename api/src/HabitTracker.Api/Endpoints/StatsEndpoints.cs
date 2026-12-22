using System.Security.Claims;
using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Endpoints;

public static class StatsEndpoints
{
    public const int MaxPeriods = 52;

    public static RouteGroupBuilder MapStatsEndpoints(this RouteGroupBuilder g)
    {
        // Completion per habit and weekly/monthly trends, for the user's today. Rules: Domain/Stats.cs.
        g.MapGet("/stats", async (ClaimsPrincipal user, AppDb db, UserClock clock, int? weeks, int? months) =>
        {
            if (weeks is < 1 or > MaxPeriods || months is < 1 or > MaxPeriods)
                return Validation.Problem($"weeks and months must be between 1 and {MaxPeriods}.");
            return Results.Ok(await BuildAsync(db, clock, user.UserId(), weeks ?? 12, months ?? 12));
        });

        return g;
    }

    /// <summary>Builds one user's stats from their active habits and all their ticks.</summary>
    public static async Task<StatsDto> BuildAsync(AppDb db, UserClock clock, string userId, int weeks, int months)
    {
        var timeZone = await db.TimeZoneOfAsync(userId);
        var today = clock.Today(timeZone);

        var rows = await db.Habits
            .Where(h => h.UserId == userId && h.ArchivedAt == null)
            .OrderBy(h => h.Order).ThenBy(h => h.Name)
            .Select(h => new { h.Id, h.Days, h.CreatedAt })
            .ToListAsync();
        var checks = await db.Checks
            .Where(c => c.UserId == userId)
            .Select(c => new { c.HabitId, c.CheckDate })
            .ToListAsync();
        var byHabit = Progress.ByHabit(checks.Select(c => (c.HabitId, c.CheckDate)));

        var habits = rows
            .Select(h => new StatsHabit(h.Id, h.Days, Stats.StartOf(UserClock.DateOf(h.CreatedAt, timeZone), Stats.Ticks(byHabit, h.Id))))
            .ToList();

        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var habitStats = habits
            .Select(h =>
            {
                var ticks = Stats.Ticks(byHabit, h.Id);
                var streak = Progress.StreakOf(ticks, today);
                return new HabitStatsDto(
                    h.Id, Iso(h.Start),
                    Dto(Stats.TallyOf(h, ticks, h.Start, today, today)),
                    Dto(Stats.TallyOf(h, ticks, monthStart, today, today)),
                    streak.Current, streak.Best);
            })
            .ToList();

        var earliest = habits.Count > 0 ? habits.Min(h => h.Start) : today;
        return new StatsDto(
            Iso(today),
            Dto(Stats.TallyAll(habits, byHabit, earliest, today, today)),
            habitStats,
            Stats.LastWeeks(today, weeks).Select(w => new PeriodDto(Iso(w.Start), Dto(Stats.TallyAll(habits, byHabit, w.Start, w.End, today)))).ToList(),
            Stats.LastMonths(today, months).Select(m => new PeriodDto(m.Start.ToString("yyyy-MM"), Dto(Stats.TallyAll(habits, byHabit, m.Start, m.End, today)))).ToList());
    }

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd");

    private static TallyDto Dto(Tally t) => new(t.Done, t.Scheduled, t.Completion);
}
