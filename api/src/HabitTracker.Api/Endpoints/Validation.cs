using System.Globalization;
using HabitTracker.Api.Dtos;

namespace HabitTracker.Api.Endpoints;

/// <summary>
/// Input rules that mirror the column limits in <see cref="Data.AppDb"/>,
/// checked before anything touches the database.
/// </summary>
internal static class Validation
{
    public const int EmailMax = 256;
    public const int PasswordMin = 8;
    public const int PasswordMaxBytes = 72; // BCrypt ignores anything past 72 bytes.
    public const int HabitIdMax = 64;
    public const int HabitNameMax = 128;
    public const int HabitEmojiMax = 64;
    public const int MaxHabits = 500;

    public static IResult Problem(string message, Dictionary<string, List<string>>? errors = null) =>
        Infrastructure.ApiProblem.BadRequest(
            message,
            errors?.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray()));

    public static bool TryParseDate(string? s, out DateOnly date) =>
        DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>Returns null when the habits are valid, otherwise a field → messages map.</summary>
    public static Dictionary<string, List<string>>? ValidateHabits(IReadOnlyList<HabitDto?>? habits)
    {
        var errors = new Dictionary<string, List<string>>();
        void Add(string key, string msg)
        {
            if (!errors.TryGetValue(key, out var list)) errors[key] = list = [];
            list.Add(msg);
        }

        if (habits is null)
        {
            Add("habits", "habits is required.");
            return errors;
        }
        if (habits.Count > MaxHabits)
            Add("habits", $"At most {MaxHabits} habits are allowed.");

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < habits.Count; i++)
        {
            var h = habits[i];
            var p = $"habits[{i}]";
            if (h is null)
            {
                Add(p, "Habit cannot be null.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(h.Id))
                Add($"{p}.id", "id is required.");
            else
            {
                if (h.Id.Length > HabitIdMax)
                    Add($"{p}.id", $"id must be at most {HabitIdMax} characters.");
                if (h.Id.Contains('|'))
                    Add($"{p}.id", "id cannot contain '|'.");
                // SQL Server's default collation is case-insensitive, so "Run" and "run" collide.
                if (!seen.Add(h.Id))
                    Add($"{p}.id", $"Duplicate habit id '{h.Id}'.");
            }

            if (string.IsNullOrWhiteSpace(h.Name))
                Add($"{p}.name", "name is required.");
            else if (h.Name.Length > HabitNameMax)
                Add($"{p}.name", $"name must be at most {HabitNameMax} characters.");

            if (h.Emoji is { Length: > HabitEmojiMax })
                Add($"{p}.emoji", $"emoji must be at most {HabitEmojiMax} characters.");

            if (h.Goal < 0)
                Add($"{p}.goal", "goal cannot be negative.");
        }

        return errors.Count == 0 ? null : errors;
    }
}
