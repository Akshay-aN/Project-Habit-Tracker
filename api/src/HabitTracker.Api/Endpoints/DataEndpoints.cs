using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using HabitTracker.Api.Data;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Infrastructure;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Endpoints;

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
                .Select(h => new HabitDto(h.Id, h.Emoji, h.Name, h.Goal, h.Order))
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

            return Results.Ok(new StoredDataDto(habits, checks, settings));
        });

        g.MapPut("/data", async (
            ClaimsPrincipal user,
            [FromBody] ReplaceAllRequest? req,
            AppDb db) =>
        {
            // Validate everything before touching the database.
            var errors = Validate(req, out var checks);
            if (errors.Count > 0)
                return ApiProblem.BadRequest("Import data is invalid.", errors);

            var userId = user.UserId();

            // All-or-nothing: if anything fails, the user's old data stays put.
            await using var tx = await db.Database.BeginTransactionAsync();

            await db.Checks.Where(c => c.UserId == userId).ExecuteDeleteAsync();
            await db.Habits.Where(h => h.UserId == userId).ExecuteDeleteAsync();

            db.Habits.AddRange(req!.Habits.Select(h => new Habit
            {
                UserId = userId,
                Id = h.Id,
                Emoji = h.Emoji ?? "",
                Name = h.Name.Trim(),
                Goal = h.Goal,
                Order = h.Order,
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
            return Results.NoContent();
        });

        return g;
    }

    // Limits mirror the column sizes in AppDb.OnModelCreating.
    private const int MaxHabitIdLength = 64;
    private const int MaxHabitNameLength = 128;
    private const int MaxEmojiLength = 64;

    private static Dictionary<string, string[]> Validate(
        ReplaceAllRequest? req,
        out List<(string HabitId, DateOnly Date)> checks)
    {
        var errors = new Dictionary<string, List<string>>();
        void Add(string key, string msg)
        {
            if (!errors.TryGetValue(key, out var list)) errors[key] = list = [];
            list.Add(msg);
        }

        checks = [];

        if (req is null)
        {
            Add("body", "Request body is required.");
            return Flatten(errors);
        }
        if (req.Habits is null) Add("habits", "habits is required (use [] for none).");
        if (req.Checks is null) Add("checks", "checks is required (use [] for none).");
        if (req.Settings.ValueKind != JsonValueKind.Object)
            Add("settings", "settings must be a JSON object.");
        if (req.Habits is null || req.Checks is null)
            return Flatten(errors);

        // SQL Server's default collation is case-insensitive, so "Run" and "run" are the same key.
        var habitIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < req.Habits.Count; i++)
        {
            var h = req.Habits[i];
            var key = $"habits[{i}]";
            if (h is null) { Add(key, "Habit cannot be null."); continue; }

            if (string.IsNullOrWhiteSpace(h.Id))
                Add($"{key}.id", "id is required.");
            else if (h.Id.Length > MaxHabitIdLength)
                Add($"{key}.id", $"id must be at most {MaxHabitIdLength} characters.");
            else if (h.Id.Contains('|'))
                Add($"{key}.id", "id cannot contain '|'.");
            else if (!habitIds.Add(h.Id))
                Add($"{key}.id", $"Duplicate habit id '{h.Id}'.");

            if (string.IsNullOrWhiteSpace(h.Name))
                Add($"{key}.name", "name is required.");
            else if (h.Name.Length > MaxHabitNameLength)
                Add($"{key}.name", $"name must be at most {MaxHabitNameLength} characters.");

            if (h.Emoji is { Length: > MaxEmojiLength })
                Add($"{key}.emoji", $"emoji must be at most {MaxEmojiLength} characters.");

            if (h.Goal < 0)
                Add($"{key}.goal", "goal cannot be negative.");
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
                Add(key, "Check must look like 'habitId|yyyy-MM-dd'.");
                continue;
            }
            if (!habitIds.TryGetValue(parts[0], out var habitId))
            {
                Add(key, $"Check refers to unknown habit id '{parts[0]}'.");
                continue;
            }
            // Duplicates would break the primary key; keep the first, drop the rest.
            if (seen.Add((habitId, date)))
                checks.Add((habitId, date));
        }

        return Flatten(errors);
    }

    private static Dictionary<string, string[]> Flatten(Dictionary<string, List<string>> errors) =>
        errors.ToDictionary(e => e.Key, e => e.Value.ToArray());
}
