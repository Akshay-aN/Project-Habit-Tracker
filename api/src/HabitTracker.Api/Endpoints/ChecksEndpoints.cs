using System.Security.Claims;
using HabitTracker.Api.Data;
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
        g.MapPut("/checks/{habitId}/{date}", async (
            ClaimsPrincipal user,
            string habitId,
            string date,
            [FromBody] SetCheckRequest? req,
            AppDb db) =>
        {
            if (req is null)
                return Validation.Problem("Request body is required, e.g. { \"done\": true }.");

            if (!Validation.TryParseDate(date, out var parsed))
                return Validation.Problem("Date must be yyyy-MM-dd.");

            if (habitId.Length > Validation.HabitIdMax)
                return HabitNotFound(habitId);

            var userId = user.UserId();

            if (req.Done)
            {
                var habitExists = await db.Habits.AnyAsync(h => h.UserId == userId && h.Id == habitId);
                if (!habitExists)
                    return HabitNotFound(habitId);

                var exists = await db.Checks.AnyAsync(c =>
                    c.UserId == userId && c.HabitId == habitId && c.CheckDate == parsed);
                if (!exists)
                {
                    db.Checks.Add(new Check { UserId = userId, HabitId = habitId, CheckDate = parsed });
                    try
                    {
                        await db.SaveChangesAsync();
                    }
                    catch (DbUpdateException ex) when (DbErrors.IsDuplicateKey(ex))
                    {
                        // A concurrent request already checked it off: the end state is what was asked for.
                    }
                    catch (DbUpdateException ex) when (DbErrors.IsForeignKeyViolation(ex))
                    {
                        // The habit was deleted between our check and the insert.
                        return HabitNotFound(habitId);
                    }
                }
            }
            else
            {
                // Unchecking is idempotent: removing a check that isn't there is fine.
                await db.Checks
                    .Where(c => c.UserId == userId && c.HabitId == habitId && c.CheckDate == parsed)
                    .ExecuteDeleteAsync();
            }
            return Results.NoContent();
        });

        return g;
    }

    private static IResult HabitNotFound(string habitId) =>
        ApiProblem.NotFound($"Habit '{habitId}' not found.");
}
