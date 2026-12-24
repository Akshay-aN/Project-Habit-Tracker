using System.Security.Claims;
using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Infrastructure;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Endpoints;

public static class HabitsEndpoints
{
    public static RouteGroupBuilder MapHabitsEndpoints(this RouteGroupBuilder g)
    {
        // List habits in display order. Archived (deleted) habits only with ?includeArchived=true.
        g.MapGet("/habits", async (ClaimsPrincipal user, AppDb db, bool? includeArchived) =>
        {
            var userId = user.UserId();
            var query = db.Habits.Where(h => h.UserId == userId);
            if (includeArchived != true)
                query = query.Where(h => h.ArchivedAt == null);

            var habits = await query.OrderBy(h => h.Order).ThenBy(h => h.Name).ToListAsync();
            return Results.Ok(habits.Select(h => h.ToDto()));
        });

        g.MapPost("/habits", async (
            ClaimsPrincipal user,
            [FromBody] CreateHabitRequest? req,
            AppDb db,
            UserClock clock,
            TimeProvider time) =>
        {
            if (req is null)
                return Validation.Problem("Request body is required.");

            var errors = new Validation.Errors();
            if (req.Id is not null)
                Validation.ValidateHabitId(req.Id, "id", errors);
            Validation.ValidateHabitFields("", req.Name, req.Emoji, req.Days, req.ReminderTime, nameRequired: true, errors);
            if (errors.Any)
                return Validation.Problem("The habit is invalid.", errors);

            var userId = user.UserId();
            var count = await db.Habits.CountAsync(h => h.UserId == userId);
            if (count >= Validation.MaxHabits)
                return Validation.Problem($"You can have at most {Validation.MaxHabits} habits, including deleted ones.");

            var id = req.Id ?? $"h{Guid.NewGuid():N}";
            if (await db.Habits.AnyAsync(h => h.UserId == userId && h.Id == id))
                return ApiProblem.Conflict($"A habit with id '{id}' already exists.");

            var order = req.Order
                ?? (count == 0 ? 0 : await db.Habits.Where(h => h.UserId == userId).MaxAsync(h => h.Order) + 1);

            var habit = new Habit
            {
                UserId = userId,
                Id = id,
                Emoji = req.Emoji ?? "",
                Name = req.Name!.Trim(),
                Days = req.Days is null ? WeekSchedule.EveryDay : WeekSchedule.FromDays(req.Days),
                Order = order,
                CreatedAt = time.GetUtcNow(),
            };
            if (!string.IsNullOrEmpty(req.ReminderTime))
                habit.SetReminder(ReminderPlan.ParseTime(req.ReminderTime), clock.LocalNow(await db.TimeZoneOfAsync(userId)));
            db.Habits.Add(habit);
            // A concurrent create with the same id surfaces as a key violation, which the global handler turns into 409.
            await db.SaveChangesAsync();
            return Results.Created($"/api/habits/{habit.Id}", habit.ToDto());
        });

        // Edit name, icon, weekdays, order or reminder time. Fields left out (null) are unchanged.
        g.MapPut("/habits/{id}", async (
            ClaimsPrincipal user,
            string id,
            [FromBody] UpdateHabitRequest? req,
            AppDb db,
            UserClock clock) =>
        {
            if (req is null)
                return Validation.Problem("Request body is required.");

            var errors = new Validation.Errors();
            Validation.ValidateHabitFields("", req.Name, req.Emoji, req.Days, req.ReminderTime, nameRequired: false, errors);
            if (errors.Any)
                return Validation.Problem("The habit is invalid.", errors);

            var userId = user.UserId();
            var habit = await db.Habits.FirstOrDefaultAsync(h => h.UserId == userId && h.Id == id);
            if (habit is null)
                return HabitNotFound(id);
            if (habit.ArchivedAt is not null)
                return HabitArchived(id);

            if (req.Name is not null)
                habit.Name = req.Name.Trim();
            if (req.Emoji is not null)
                habit.Emoji = req.Emoji;
            if (req.Days is not null)
                habit.Days = WeekSchedule.FromDays(req.Days);
            if (req.Order is not null)
                habit.Order = req.Order.Value;
            if (req.ReminderTime is not null)
            {
                var reminder = ReminderPlan.ParseTime(req.ReminderTime);
                if (reminder != habit.ReminderTime)
                    habit.SetReminder(reminder, clock.LocalNow(await db.TimeZoneOfAsync(userId)));
            }

            await db.SaveChangesAsync();
            return Results.Ok(habit.ToDto());
        });

        // Set the display order: the habits listed get Order 0, 1, 2 … in that sequence.
        g.MapPut("/habits/order", async (
            ClaimsPrincipal user,
            [FromBody] ReorderHabitsRequest? req,
            AppDb db) =>
        {
            if (req?.Ids is null)
                return Validation.Problem("ids is required.");
            if (req.Ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != req.Ids.Count)
                return Validation.Problem("ids must not repeat.");

            var userId = user.UserId();
            var habits = await db.Habits
                .Where(h => h.UserId == userId && req.Ids.Contains(h.Id))
                .ToDictionaryAsync(h => h.Id, StringComparer.OrdinalIgnoreCase);

            var unknown = req.Ids.Where(i => !habits.ContainsKey(i)).ToList();
            if (unknown.Count > 0)
                return HabitNotFound(string.Join("', '", unknown));

            for (var i = 0; i < req.Ids.Count; i++)
                habits[req.Ids[i]].Order = i;

            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // "Delete" archives the habit: it disappears from lists and can't be ticked, but its history is kept.
        g.MapDelete("/habits/{id}", async (
            ClaimsPrincipal user,
            string id,
            AppDb db,
            TimeProvider time) =>
        {
            var userId = user.UserId();
            var habit = await db.Habits.FirstOrDefaultAsync(h => h.UserId == userId && h.Id == id);
            if (habit is null)
                return HabitNotFound(id);

            if (habit.ArchivedAt is null)
            {
                habit.ArchivedAt = time.GetUtcNow();
                await db.SaveChangesAsync();
            }
            return Results.NoContent();
        });

        return g;
    }

    /// <summary>Sets a habit's own reminder. A time that has already passed today starts tomorrow.</summary>
    internal static void SetReminder(this Habit habit, TimeOnly? at, DateTime localNow)
    {
        habit.ReminderTime = at;
        habit.LastReminderDate = at is { } t ? new ReminderPlan(true, t).HandledAfterChange(localNow) : null;
    }

    internal static IResult HabitNotFound(string id) => ApiProblem.NotFound($"Habit '{id}' not found.");

    internal static IResult HabitArchived(string id) =>
        ApiProblem.Conflict($"Habit '{id}' has been deleted, so it can't be changed or ticked.");
}
