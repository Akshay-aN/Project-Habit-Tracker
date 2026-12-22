using System.Security.Claims;
using HabitTracker.Api.Data;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Endpoints;

public static class HabitsEndpoints
{
    public static RouteGroupBuilder MapHabitsEndpoints(this RouteGroupBuilder g)
    {
        g.MapPut("/habits", async (
            ClaimsPrincipal user,
            [FromBody] SaveHabitsRequest? req,
            AppDb db) =>
        {
            var errors = Validation.ValidateHabits(req?.Habits);
            if (errors is not null)
                return Validation.Problem("Some habits are invalid.", errors);

            var userId = user.UserId();
            var ids = req!.Habits.Select(h => h.Id).ToList();
            var existingById = await db.Habits
                .Where(h => h.UserId == userId && ids.Contains(h.Id))
                .ToDictionaryAsync(h => h.Id, StringComparer.OrdinalIgnoreCase);

            foreach (var h in req.Habits)
            {
                if (existingById.TryGetValue(h.Id, out var existing))
                {
                    existing.Emoji = h.Emoji ?? "";
                    existing.Name = h.Name.Trim();
                    existing.Goal = h.Goal;
                    existing.Order = h.Order;
                }
                else
                {
                    db.Habits.Add(new Habit
                    {
                        UserId = userId,
                        Id = h.Id,
                        Emoji = h.Emoji ?? "",
                        Name = h.Name.Trim(),
                        Goal = h.Goal,
                        Order = h.Order,
                    });
                }
            }
            // A concurrent request inserting the same new habit surfaces as a
            // key violation, which the global handler turns into 409.
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        g.MapDelete("/habits/{id}", async (
            ClaimsPrincipal user,
            string id,
            AppDb db) =>
        {
            var userId = user.UserId();
            await db.Checks.Where(c => c.UserId == userId && c.HabitId == id).ExecuteDeleteAsync();
            await db.Habits.Where(h => h.UserId == userId && h.Id == id).ExecuteDeleteAsync();
            return Results.NoContent();
        });

        return g;
    }
}
