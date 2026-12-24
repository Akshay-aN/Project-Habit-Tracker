using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Infrastructure;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Endpoints;

/// <summary>Whole-account load and backup restore. Archived habits and their ticks are included.</summary>
public static class DataEndpoints
{
    public static RouteGroupBuilder MapDataEndpoints(this RouteGroupBuilder g)
    {
        g.MapGet("/data", async (ClaimsPrincipal user, AppDb db) =>
        {
            var userId = user.UserId();

            var habits = await db.Habits
                .Where(h => h.UserId == userId)
                .OrderBy(h => h.Order)
                .ToListAsync();

            var checkRows = await db.Checks
                .Where(c => c.UserId == userId)
                .Select(c => new { c.HabitId, c.CheckDate })
                .ToListAsync();

            var checks = checkRows
                .Select(c => $"{c.HabitId}|{c.CheckDate:yyyy-MM-dd}")
                .ToList();

            var settingsRow = await db.Settings.FindAsync(userId);
            JsonElement? settings = null;
            if (settingsRow is not null)
            {
                using var doc = JsonDocument.Parse(settingsRow.DataJson);
                settings = doc.RootElement.Clone();
            }

            return Results.Ok(new StoredDataDto(habits.Select(h => h.ToDto()).ToList(), checks, settings, settingsRow?.TimeZone));
        });

        // Restore a backup: replaces all of the user's habits, ticks and settings. The saved time zone is kept.
        g.MapPut("/data", async (
            ClaimsPrincipal user,
            [FromBody] ReplaceAllRequest? req,
            AppDb db,
            UserClock clock,
            TimeProvider time) =>
        {
            var userId = user.UserId();
            var timeZone = await db.TimeZoneOfAsync(userId);
            var latest = clock.LatestTickableDate(timeZone);

            // Validate everything before touching the database.
            var errors = Validate(req, latest, out var checks);
            if (errors.Any)
                return Validation.Problem("Import data is invalid.", errors);

            // All-or-nothing: if anything fails, the user's old data stays put. It runs inside the
            // execution strategy so a transient SQL error (e.g. Azure SQL waking up) retries the whole thing.
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var tx = await db.Database.BeginTransactionAsync();

                await db.Checks.Where(c => c.UserId == userId).ExecuteDeleteAsync();
                await db.Habits.Where(h => h.UserId == userId).ExecuteDeleteAsync();

                var now = time.GetUtcNow();
                var localNow = clock.LocalNow(timeZone);
                db.Habits.AddRange(req!.Habits!.Select(h =>
                {
                    var habit = new Habit
                    {
                        UserId = userId,
                        Id = h!.Id!,
                        Emoji = h.Emoji ?? "",
                        Name = h.Name!.Trim(),
                        Days = h.Days is null ? WeekSchedule.EveryDay : WeekSchedule.FromDays(h.Days),
                        Order = h.Order,
                        CreatedAt = now,
                        ArchivedAt = h.ArchivedAt,
                    };
                    habit.SetReminder(ReminderPlan.ParseTime(h.ReminderTime), localNow);
                    return habit;
                }));

                db.Checks.AddRange(checks.Select(c =>
                    new Check { UserId = userId, HabitId = c.HabitId, CheckDate = c.Date }));

                var raw = req.Settings.GetRawText();
                var existing = await db.Settings.FindAsync(userId);
                if (existing is null)
                    db.Settings.Add(new UserSettings { UserId = userId, DataJson = raw });
                else
                    existing.DataJson = raw;

                await db.SaveChangesAsync();
                await tx.CommitAsync();
            });
            return Results.NoContent();
        });

        return g;
    }

    private static Validation.Errors Validate(
        ReplaceAllRequest? req,
        DateOnly latest,
        out List<(string HabitId, DateOnly Date)> checks)
    {
        var errors = new Validation.Errors();
        checks = [];

        if (req is null)
        {
            errors.Add("body", "Request body is required.");
            return errors;
        }
        if (req.Habits is null)
            errors.Add("habits", "habits is required (use [] for none).");
        if (req.Checks is null)
            errors.Add("checks", "checks is required (use [] for none).");
        if (req.Settings.ValueKind != JsonValueKind.Object)
            errors.Add("settings", "settings must be a JSON object.");
        if (req.Habits is null || req.Checks is null)
            return errors;
        if (req.Habits.Count > Validation.MaxHabits)
            errors.Add("habits", $"At most {Validation.MaxHabits} habits are allowed.");

        // SQL Server's default collation is case-insensitive, so "Run" and "run" are the same key.
        var habitIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < req.Habits.Count; i++)
        {
            var h = req.Habits[i];
            var key = $"habits[{i}]";
            if (h is null)
            {
                errors.Add(key, "Habit cannot be null.");
                continue;
            }

            var before = errors.Map.Count;
            Validation.ValidateHabitId(h.Id, $"{key}.id", errors);
            if (errors.Map.Count == before && !habitIds.Add(h.Id!))
                errors.Add($"{key}.id", $"Duplicate habit id '{h.Id}'.");

            Validation.ValidateHabitFields($"{key}.", h.Name, h.Emoji, h.Days, h.ReminderTime, nameRequired: true, errors);
        }

        var seen = new HashSet<(string, DateOnly)>();
        for (var i = 0; i < req.Checks.Count; i++)
        {
            var raw = req.Checks[i];
            var key = $"checks[{i}]";
            var parts = raw?.Split('|');
            if (parts is not { Length: 2 } ||
                !DateOnly.TryParseExact(parts[1], "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                errors.Add(key, "Check must look like 'habitId|yyyy-MM-dd'.");
                continue;
            }
            if (!habitIds.TryGetValue(parts[0], out var habitId))
            {
                errors.Add(key, $"Check refers to unknown habit id '{parts[0]}'.");
                continue;
            }
            if (date > latest)
            {
                errors.Add(key, $"Check is on a future date ({parts[1]}).");
                continue;
            }
            // Duplicates would break the primary key; keep the first, drop the rest.
            if (seen.Add((habitId, date)))
                checks.Add((habitId, date));
        }

        return errors;
    }
}
