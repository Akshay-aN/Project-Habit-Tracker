using System.Text.Json;

namespace HabitTracker.Api.Dtos;

/// <summary>A habit as the API returns it. Days are 0 = Sunday … 6 = Saturday.</summary>
public record HabitDto(string Id, string Emoji, string Name, int[] Days, int Order, DateTimeOffset? ArchivedAt);

public record CreateHabitRequest(string? Id, string? Emoji, string? Name, int[]? Days, int? Order);

public record UpdateHabitRequest(string? Emoji, string? Name, int[]? Days, int? Order);

public record ReorderHabitsRequest(List<string>? Ids);

public record SetCheckRequest(bool Done);

public record CheckDto(string HabitId, string Date);

public record MonthChecksDto(string Month, List<CheckDto> Checks);

public record TodayHabitDto(string Id, string Emoji, string Name, bool Done);

/// <summary>The user's today, in their time zone, with the habits scheduled for it.</summary>
public record TodayDto(string Date, string? TimeZone, List<TodayHabitDto> Habits);

public record SetTimeZoneRequest(string? TimeZone);

public record StoredDataDto(List<HabitDto> Habits, List<string> Checks, JsonElement? Settings, string? TimeZone);

/// <summary>
/// A habit in a backup file. Days is optional: backups from the old app have a monthly "goal"
/// instead, which is ignored, and those habits become every-day habits.
/// </summary>
public record ImportHabitDto(string? Id, string? Emoji, string? Name, int[]? Days, int Order, DateTimeOffset? ArchivedAt);

public record ReplaceAllRequest(List<ImportHabitDto?>? Habits, List<string?>? Checks, JsonElement Settings);
