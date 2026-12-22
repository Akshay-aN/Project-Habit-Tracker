using System.Security.Claims;
using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Endpoints;

public static class TodayEndpoints
{
    public static RouteGroupBuilder MapTodayEndpoints(this RouteGroupBuilder g)
    {
        // The Today checklist: the user's today (in their time zone) and the habits scheduled for it.
        // timeZone is null until the app saves one; "today" is then the UTC date.
        g.MapGet("/today", async (ClaimsPrincipal user, AppDb db, UserClock clock) =>
        {
            var userId = user.UserId();
            var timeZone = await db.TimeZoneOfAsync(userId);
            var today = clock.Today(timeZone);

            var habits = await db.Habits
                .Where(h => h.UserId == userId && h.ArchivedAt == null)
                .OrderBy(h => h.Order).ThenBy(h => h.Name)
                .ToListAsync();

            var done = await db.Checks
                .Where(c => c.UserId == userId && c.CheckDate == today)
                .Select(c => c.HabitId)
                .ToListAsync();
            var doneSet = done.ToHashSet(StringComparer.OrdinalIgnoreCase);

            var list = habits
                .Where(h => WeekSchedule.IsScheduled(h.Days, today))
                .Select(h => new TodayHabitDto(h.Id, h.Emoji, h.Name, doneSet.Contains(h.Id)))
                .ToList();

            return Results.Ok(new TodayDto(today.ToString("yyyy-MM-dd"), timeZone, list));
        });

        return g;
    }
}
