namespace HabitTracker.Api.Domain;

/// <summary>
/// Works out calendar dates in a user's own time zone. Ticks are stored as plain dates,
/// so "today" must be the user's today, not the server's.
/// </summary>
public sealed class UserClock(TimeProvider time)
{
    public const int TimeZoneMax = 64;

    // UTC+14 (e.g. Pacific/Kiritimati) is the first place on earth to reach each new date.
    private static readonly TimeSpan EarliestOffset = TimeSpan.FromHours(14);

    public static bool IsValidTimeZone(string? id) =>
        !string.IsNullOrWhiteSpace(id) && id.Length <= TimeZoneMax && TimeZoneInfo.TryFindSystemTimeZoneById(id, out _);

    /// <summary>Today's date for the user. Without a saved time zone, UTC is used.</summary>
    public DateOnly Today(string? timeZoneId)
    {
        var now = time.GetUtcNow();
        return Find(timeZoneId) is { } tz
            ? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, tz).DateTime)
            : DateOnly.FromDateTime(now.UtcDateTime);
    }

    /// <summary>
    /// The latest date the user may tick. With a saved time zone that is their today.
    /// Without one, it is today's date at UTC+14, so a user's real today is never rejected.
    /// </summary>
    public DateOnly LatestTickableDate(string? timeZoneId) =>
        Find(timeZoneId) is not null
            ? Today(timeZoneId)
            : DateOnly.FromDateTime(time.GetUtcNow().ToOffset(EarliestOffset).DateTime);

    private static TimeZoneInfo? Find(string? id) =>
        !string.IsNullOrWhiteSpace(id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz) ? tz : null;
}
