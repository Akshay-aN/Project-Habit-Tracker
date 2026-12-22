using System.Security.Claims;
using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Endpoints;

public static class ProgressEndpoints
{
    public static RouteGroupBuilder MapProgressEndpoints(this RouteGroupBuilder g)
    {
        // Streaks and badges for the signed-in user. The web app works these out itself so ticks
        // update at once; this endpoint is the server's answer (also for the admin dashboard later).
        g.MapGet("/progress", async (ClaimsPrincipal user, AppDb db, UserClock clock) =>
            Results.Ok(await BuildAsync(db, clock, user.UserId())));

        return g;
    }

    /// <summary>Builds one user's progress from their active habits and all their ticks.</summary>
    public static async Task<ProgressDto> BuildAsync(AppDb db, UserClock clock, string userId)
    {
        var today = clock.Today(await db.TimeZoneOfAsync(userId));

        var habits = await db.Habits
            .Where(h => h.UserId == userId && h.ArchivedAt == null)
            .OrderBy(h => h.Order).ThenBy(h => h.Name)
            .Select(h => new ProgressHabit(h.Id, h.Days))
            .ToListAsync();

        var checks = await db.Checks
            .Where(c => c.UserId == userId)
            .Select(c => new { c.HabitId, c.CheckDate })
            .ToListAsync();
        var byHabit = Progress.ByHabit(checks.Select(c => (c.HabitId, c.CheckDate)));

        var perfect = Progress.PerfectDays(habits, byHabit);
        var perfectStreak = Progress.StreakOf(perfect, today);
        var habitStreaks = habits
            .Select(h =>
            {
                var s = Progress.StreakOf(byHabit.GetValueOrDefault(h.Id) ?? [], today);
                return new HabitStreakDto(h.Id, s.Current, s.Best);
            })
            .ToList();
        var badges = Progress.Badges(habits, byHabit, checks.Count, today)
            .Select(b => new BadgeDto(b.Id, b.Group, b.Earned, b.Progress))
            .ToList();

        return new ProgressDto(
            today.ToString("yyyy-MM-dd"), checks.Count, perfect.Count,
            new StreakDto(perfectStreak.Current, perfectStreak.Best), habitStreaks, badges);
    }
}
