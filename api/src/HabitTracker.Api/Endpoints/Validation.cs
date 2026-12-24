using System.Globalization;
using System.Text.RegularExpressions;
using HabitTracker.Api.Domain;

namespace HabitTracker.Api.Endpoints;

/// <summary>
/// Input rules that mirror the column limits in <see cref="Data.AppDb"/>,
/// checked before anything touches the database.
/// </summary>
internal static partial class Validation
{
    public const int HabitIdMax = 64;
    public const int HabitNameMax = 128;
    public const int HabitEmojiMax = 64;
    public const int MaxHabits = 500;

    /// <summary>Collects field → messages, in the shape <see cref="Problem"/> expects.</summary>
    public sealed class Errors
    {
        public Dictionary<string, List<string>> Map { get; } = [];
        public bool Any => Map.Count > 0;

        public void Add(string key, string message)
        {
            if (!Map.TryGetValue(key, out var list))
                Map[key] = list = [];
            list.Add(message);
        }
    }

    public static IResult Problem(string message, Dictionary<string, List<string>>? errors = null) =>
        Infrastructure.ApiProblem.BadRequest(
            message,
            errors?.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray()));

    public static IResult Problem(string message, Errors errors) => Problem(message, errors.Map);

    public static bool TryParseDate(string? s, out DateOnly date) =>
        DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    public static bool TryParseMonth(string? s, out DateOnly firstDay) =>
        DateOnly.TryParseExact(s + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out firstDay)
        && s!.Length == 7;

    // Ids appear in URLs, so keep them to URL-safe characters. "order" is taken by PUT /api/habits/order.
    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex HabitIdRegex();

    public static void ValidateHabitId(string? id, string key, Errors errors)
    {
        if (string.IsNullOrWhiteSpace(id))
            errors.Add(key, "id is required.");
        else if (!HabitIdRegex().IsMatch(id))
            errors.Add(key, $"id must be 1–{HabitIdMax} letters, digits, '-' or '_'.");
        else if (id.Equals("order", StringComparison.OrdinalIgnoreCase))
            errors.Add(key, "id 'order' is reserved.");
    }

    /// <summary>Checks a habit's editable fields. Null fields are skipped unless required.</summary>
    public static void ValidateHabitFields(string prefix, string? name, string? emoji, int[]? days, string? reminderTime, bool nameRequired, Errors errors)
    {
        if (name is null)
        {
            if (nameRequired)
                errors.Add($"{prefix}name", "name is required.");
        }
        else if (string.IsNullOrWhiteSpace(name))
            errors.Add($"{prefix}name", "name is required.");
        else if (name.Trim().Length > HabitNameMax)
            errors.Add($"{prefix}name", $"name must be at most {HabitNameMax} characters.");

        if (emoji is { Length: > HabitEmojiMax })
            errors.Add($"{prefix}emoji", $"emoji must be at most {HabitEmojiMax} characters.");

        if (!string.IsNullOrEmpty(reminderTime) && ReminderPlan.ParseTime(reminderTime) is null)
            errors.Add($"{prefix}reminderTime", "reminderTime must look like \"07:30\", or be empty for none.");

        if (days is not null)
        {
            if (days.Length == 0)
                errors.Add($"{prefix}days", "days must include at least one weekday.");
            else if (days.Any(d => !WeekSchedule.IsValidDay(d)))
                errors.Add($"{prefix}days", "days must be numbers from 0 (Sunday) to 6 (Saturday).");
        }
    }
}
