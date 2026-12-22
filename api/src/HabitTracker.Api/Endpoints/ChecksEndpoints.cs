using System.Security.Claims;
using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Infrastructure;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Endpoints;

public static class ChecksEndpoints
{
    public static RouteGroupBuilder MapChecksEndpoints(this RouteGroupBuilder g)
    {
        // All ticks in one month, e.g. GET /api/checks?month=2026-12.
        // Ticks of archived (deleted) habits only with ?includeArchived=true.
        g.MapGet("/checks", async (ClaimsPrincipal user, AppDb db, string? month, bool? includeArchived) =>
        {
            if (!Validation.TryParseMonth(month, out var first))
                return Validation.Problem("month is required, as yyyy-MM.");
            var last = first.AddMonths(1).AddDays(-1);

            var userId = user.UserId();
            var habitIds = db.Habits.Where(h => h.UserId == userId);
            if (includeArchived != true)
                habitIds = habitIds.Where(h => h.ArchivedAt == null);

            var rows = await db.Checks
                .Where(c => c.UserId == userId && c.CheckDate >= first && c.CheckDate <= last)
                .Where(c => habitIds.Any(h => h.Id == c.HabitId))
                .OrderBy(c => c.CheckDate)
                .Select(c => new { c.HabitId, c.CheckDate })
                .ToListAsync();

            var checks = rows.Select(c => new CheckDto(c.HabitId, c.CheckDate.ToString("yyyy-MM-dd"))).ToList();
            return Results.Ok(new MonthChecksDto(month!, checks));
        });

        // Tick (done: true) or untick (done: false) a habit on a date. Any past date is allowed;
        // future dates (in the user's time zone) and deleted habits are not. Days the habit
        // isn't scheduled on can still be ticked.
        g.MapPut("/checks/{habitId}/{date}", async (
            ClaimsPrincipal user,
            string habitId,
            string date,
            [FromBody] SetCheckRequest? req,
            AppDb db,
            UserClock clock) =>
        {
            if (req is null)
                return Validation.Problem("Request body is required, e.g. { \"done\": true }.");

            if (!Validation.TryParseDate(date, out var parsed))
                return Validation.Problem("Date must be yyyy-MM-dd.");

            if (habitId.Length > Validation.HabitIdMax)
                return HabitsEndpoints.HabitNotFound(habitId);

            var userId = user.UserId();

            var habit = await db.Habits
                .Where(h => h.UserId == userId && h.Id == habitId)
                .Select(h => new { h.Id, h.ArchivedAt })
                .FirstOrDefaultAsync();
            if (habit is null)
                return HabitsEndpoints.HabitNotFound(habitId);
            if (habit.ArchivedAt is not null)
                return HabitsEndpoints.HabitArchived(habitId);

            var latest = clock.LatestTickableDate(await db.TimeZoneOfAsync(userId));
            if (parsed > latest)
                return Validation.Problem($"You can't tick a future date. The latest date you can tick is {latest:yyyy-MM-dd}.");

            if (req.Done)
            {
                var exists = await db.Checks.AnyAsync(c =>
                    c.UserId == userId && c.HabitId == habit.Id && c.CheckDate == parsed);
                if (!exists)
                {
                    db.Checks.Add(new Check { UserId = userId, HabitId = habit.Id, CheckDate = parsed });
                    try
                    {
                        await db.SaveChangesAsync();
                    }
                    catch (DbUpdateException ex) when (DbErrors.IsDuplicateKey(ex))
                    {
                        // A concurrent request already ticked it: the end state is what was asked for.
                    }
                }
            }
            else
            {
                // Unticking is idempotent: removing a tick that isn't there is fine.
                await db.Checks
                    .Where(c => c.UserId == userId && c.HabitId == habit.Id && c.CheckDate == parsed)
                    .ExecuteDeleteAsync();
            }
            return Results.NoContent();
        });

        return g;
    }
}
