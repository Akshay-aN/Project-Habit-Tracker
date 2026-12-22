using HabitTracker.Api.Dtos;
using HabitTracker.Api.Endpoints;

namespace HabitTracker.Api.Tests;

public class ValidationTests
{
    [Theory]
    [InlineData("2026-12-22", true)]
    [InlineData("2026-02-30", false)]
    [InlineData("22-12-2026", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void TryParseDate_accepts_only_yyyy_MM_dd(string? input, bool expected)
    {
        Assert.Equal(expected, Validation.TryParseDate(input, out _));
    }

    [Fact]
    public void ValidateHabits_returns_null_for_valid_habits()
    {
        var habits = new List<HabitDto?> { new("h1", "water", "Water Intake", 31, 0) };
        Assert.Null(Validation.ValidateHabits(habits));
    }

    [Fact]
    public void ValidateHabits_rejects_duplicate_ids_case_insensitively()
    {
        var habits = new List<HabitDto?>
        {
            new("Run", "fire", "Run", 20, 0),
            new("run", "fire", "Run again", 20, 1),
        };
        var errors = Validation.ValidateHabits(habits);
        Assert.NotNull(errors);
        Assert.Contains("habits[1].id", errors.Keys);
    }

    [Fact]
    public void ValidateHabits_rejects_missing_name_and_pipe_in_id()
    {
        var habits = new List<HabitDto?> { new("a|b", "", " ", 10, 0) };
        var errors = Validation.ValidateHabits(habits);
        Assert.NotNull(errors);
        Assert.Contains("habits[0].id", errors.Keys);
        Assert.Contains("habits[0].name", errors.Keys);
    }
}
