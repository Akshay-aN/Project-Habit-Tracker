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

    // Renamed time zones that browsers still report by their old name, e.g. Chrome in India says "Asia/Calcutta".
    // Ubuntu 24.04, which .NET runs on in Azure, no longer knows these names (Windows does, so it works locally).
    private static readonly Dictionary<string, string> Renamed = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Africa/Asmera"] = "Africa/Asmara",
        ["America/Buenos_Aires"] = "America/Argentina/Buenos_Aires",
        ["America/Catamarca"] = "America/Argentina/Catamarca",
        ["America/Cordoba"] = "America/Argentina/Cordoba",
        ["America/Godthab"] = "America/Nuuk",
        ["America/Indianapolis"] = "America/Indiana/Indianapolis",
        ["America/Jujuy"] = "America/Argentina/Jujuy",
        ["America/Louisville"] = "America/Kentucky/Louisville",
        ["America/Mendoza"] = "America/Argentina/Mendoza",
        ["Asia/Calcutta"] = "Asia/Kolkata",
        ["Asia/Katmandu"] = "Asia/Kathmandu",
        ["Asia/Rangoon"] = "Asia/Yangon",
        ["Asia/Saigon"] = "Asia/Ho_Chi_Minh",
        ["Atlantic/Faeroe"] = "Atlantic/Faroe",
        ["Europe/Kiev"] = "Europe/Kyiv",
        ["Pacific/Enderbury"] = "Pacific/Kanton",
        ["Pacific/Ponape"] = "Pacific/Guadalcanal",
        ["Pacific/Truk"] = "Pacific/Port_Moresby",
    };

    /// <summary>The current name of a time zone: "Asia/Calcutta" becomes "Asia/Kolkata". Others stay as they are.</summary>
    public static string CurrentName(string id) => Renamed.GetValueOrDefault(id, id);

    public static bool IsValidTimeZone(string? id) => id is { Length: <= TimeZoneMax } && Find(id) is not null;

    /// <summary>Today's date for the user. Without a saved time zone, UTC is used.</summary>
    public DateOnly Today(string? timeZoneId) => DateOnly.FromDateTime(LocalNow(timeZoneId));

    /// <summary>The date and time on the user's clock. Without a saved time zone, UTC is used.</summary>
    public DateTime LocalNow(string? timeZoneId)
    {
        var now = time.GetUtcNow();
        return Find(timeZoneId) is { } tz ? TimeZoneInfo.ConvertTime(now, tz).DateTime : now.UtcDateTime;
    }

    /// <summary>The calendar date of a moment in the user's time zone (UTC without one).</summary>
    public static DateOnly DateOf(DateTimeOffset moment, string? timeZoneId) =>
        Find(timeZoneId) is { } tz
            ? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, tz).DateTime)
            : DateOnly.FromDateTime(moment.UtcDateTime);

    /// <summary>
    /// The latest date the user may tick. With a saved time zone that is their today.
    /// Without one, it is today's date at UTC+14, so a user's real today is never rejected.
    /// </summary>
    public DateOnly LatestTickableDate(string? timeZoneId) =>
        Find(timeZoneId) is not null
            ? Today(timeZoneId)
            : DateOnly.FromDateTime(time.GetUtcNow().ToOffset(EarliestOffset).DateTime);

    private static TimeZoneInfo? Find(string? id) =>
        !string.IsNullOrWhiteSpace(id) && TimeZoneInfo.TryFindSystemTimeZoneById(CurrentName(id), out var tz) ? tz : null;
}
