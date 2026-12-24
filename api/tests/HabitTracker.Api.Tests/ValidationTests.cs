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

    [Theory]
    [InlineData("2026-12", true)]
    [InlineData("2026-13", false)]
    [InlineData("2026-1", false)]
    [InlineData("2026-12-01", false)]
    [InlineData(null, false)]
    public void TryParseMonth_accepts_only_yyyy_MM(string? input, bool expected)
    {
        Assert.Equal(expected, Validation.TryParseMonth(input, out _));
    }

    [Theory]
    [InlineData("h1", true)]
    [InlineData("h_my-habit", true)]
    [InlineData("a|b", false)]
    [InlineData("has space", false)]
    [InlineData("order", false)]
    [InlineData("", false)]
    public void ValidateHabitId(string id, bool valid)
    {
        var errors = new Validation.Errors();
        Validation.ValidateHabitId(id, "id", errors);
        Assert.Equal(valid, !errors.Any);
    }

    [Fact]
    public void ValidateHabitFields_accepts_a_valid_habit()
    {
        var errors = new Validation.Errors();
        Validation.ValidateHabitFields("", "Water Intake", "water", [1, 3, 5], reminderTime: null, nameRequired: true, errors);
        Assert.False(errors.Any);
    }

    [Fact]
    public void ValidateHabitFields_rejects_blank_name_and_bad_days()
    {
        var errors = new Validation.Errors();
        Validation.ValidateHabitFields("", " ", "", [7], reminderTime: null, nameRequired: true, errors);
        Assert.Contains("name", errors.Map.Keys);
        Assert.Contains("days", errors.Map.Keys);
    }

    [Fact]
    public void ValidateHabitFields_rejects_an_empty_schedule()
    {
        var errors = new Validation.Errors();
        Validation.ValidateHabitFields("", null, null, [], reminderTime: null, nameRequired: false, errors);
        Assert.Contains("days", errors.Map.Keys);
    }
}
