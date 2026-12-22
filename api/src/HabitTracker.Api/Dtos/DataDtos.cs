using System.Text.Json;

namespace HabitTracker.Api.Dtos;

public record HabitDto(string Id, string Emoji, string Name, int Goal, int Order);

public record StoredDataDto(
    List<HabitDto> Habits,
    List<string> Checks,
    JsonElement? Settings);

public record SaveHabitsRequest(List<HabitDto> Habits);

public record SetCheckRequest(bool Done);

public record ReplaceAllRequest(
    List<HabitDto> Habits,
    List<string> Checks,
    JsonElement Settings);
