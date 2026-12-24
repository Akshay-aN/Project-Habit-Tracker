using System.Text.Json;

namespace HabitTracker.Api.Dtos;

/// <summary>A habit as the API returns it. Days are 0 = Sunday … 6 = Saturday. ReminderTime is "HH:mm" or null.</summary>
public record HabitDto(string Id, string Emoji, string Name, int[] Days, int Order, DateTimeOffset? ArchivedAt, string? ReminderTime);

public record CreateHabitRequest(string? Id, string? Emoji, string? Name, int[]? Days, int? Order, string? ReminderTime);

/// <summary>Null fields stay as they are; an empty ReminderTime removes it.</summary>
public record UpdateHabitRequest(string? Emoji, string? Name, int[]? Days, int? Order, string? ReminderTime);

public record ReorderHabitsRequest(List<string>? Ids);

public record SetCheckRequest(bool Done);

public record CheckDto(string HabitId, string Date);

public record MonthChecksDto(string Month, List<CheckDto> Checks);

public record TodayHabitDto(string Id, string Emoji, string Name, bool Done);

/// <summary>The user's today, in their time zone, with the habits scheduled for it.</summary>
public record TodayDto(string Date, string? TimeZone, List<TodayHabitDto> Habits);

public record SetTimeZoneRequest(string? TimeZone);

public record PushKeyDto(string PublicKey);

public record PushKeysRequest(string? P256dh, string? Auth);

/// <summary>A browser's push subscription, as PushSubscription.toJSON() gives it.</summary>
public record PushDeviceRequest(string? Endpoint, PushKeysRequest? Keys);

public record RemovePushDeviceRequest(string? Endpoint);

/// <summary>How many devices the test notification was sent to.</summary>
public record PushTestDto(int Sent);

public record StoredDataDto(List<HabitDto> Habits, List<string> Checks, JsonElement? Settings, string? TimeZone);

/// <summary>
/// A habit in a backup file. Days is optional: backups from the old app have a monthly "goal"
/// instead, which is ignored, and those habits become every-day habits.
/// </summary>
public record ImportHabitDto(string? Id, string? Emoji, string? Name, int[]? Days, int Order, DateTimeOffset? ArchivedAt, string? ReminderTime);

public record ReplaceAllRequest(List<ImportHabitDto?>? Habits, List<string?>? Checks, JsonElement Settings);

public record StreakDto(int Current, int Best);

public record HabitStreakDto(string Id, int Current, int Best);

public record BadgeDto(string Id, string Group, bool Earned, double Progress);

/// <summary>
/// Streaks and badges, worked out on the server for the user's today. Earned is whether the badge's
/// rule is met now; the app also keeps badges shown as earned once seen (settings.seenBadges).
/// </summary>
public record ProgressDto(
    string Today, int TotalTicks, int PerfectDays, StreakDto PerfectStreak, List<HabitStreakDto> Habits, List<BadgeDto> Badges);

/// <summary>Ticks on scheduled days out of scheduled days, up to today. Completion is null when nothing was scheduled.</summary>
public record TallyDto(int Done, int Scheduled, double? Completion);

/// <summary>One habit's numbers: completion since it started, this month, and its streaks.</summary>
public record HabitStatsDto(string Id, string Start, TallyDto AllTime, TallyDto ThisMonth, int CurrentStreak, int BestStreak);

/// <summary>A week (Monday to Sunday, start date) or month ("yyyy-MM") in a trend.</summary>
public record PeriodDto(string Period, TallyDto Tally);

public record StatsDto(string Today, TallyDto AllTime, List<HabitStatsDto> Habits, List<PeriodDto> Weeks, List<PeriodDto> Months);
