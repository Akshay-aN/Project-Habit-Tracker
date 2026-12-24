using System.Globalization;
using System.Text.Json;

namespace HabitTracker.Api.Domain;

/// <summary>When a user wants their daily reminder, read from the app's settings JSON.</summary>
public readonly record struct ReminderPlan(bool Enabled, TimeOnly Time)
{
    /// <summary>
    /// A reminder can go out this long after its time. The free Azure plan sleeps when idle, so the
    /// server may wake up late; much later than this, a reminder is no longer useful.
    /// </summary>
    public static readonly TimeSpan LatestDelay = TimeSpan.FromHours(3);

    public static readonly TimeOnly DefaultTime = new(20, 0);

    /// <summary>Reads notifyEnabled and reminderTime ("HH:mm"). Missing or odd values mean off, or 20:00.</summary>
    public static ReminderPlan Read(string settingsJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(settingsJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new(false, DefaultTime);
            var enabled = root.TryGetProperty("notifyEnabled", out var on) && on.ValueKind == JsonValueKind.True;
            var time = root.TryGetProperty("reminderTime", out var t) && t.ValueKind == JsonValueKind.String
                && TimeOnly.TryParseExact(t.GetString(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
                ? parsed
                : DefaultTime;
            return new(enabled, time);
        }
        catch (JsonException)
        {
            return new(false, DefaultTime);
        }
    }

    /// <summary>Whether today's reminder should go out now. <paramref name="handled"/> is the last date already dealt with.</summary>
    public bool IsDue(DateTime localNow, DateOnly? handled)
    {
        if (!Enabled || handled >= DateOnly.FromDateTime(localNow))
            return false;
        var late = localNow.TimeOfDay - Time.ToTimeSpan();
        return late >= TimeSpan.Zero && late <= LatestDelay;
    }

    /// <summary>
    /// The "handled" date after the user turns reminders on or picks a new time: a time still to come today
    /// gets a reminder today, and one that has passed starts tomorrow instead of firing at once.
    /// </summary>
    public DateOnly? HandledAfterChange(DateTime localNow) =>
        Time < new TimeOnly(localNow.Hour, localNow.Minute) ? DateOnly.FromDateTime(localNow) : null;
}
