using System.Net;
using System.Net.Http.Json;
using System.Text;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Tests.Infrastructure;

namespace HabitTracker.Api.Tests;

public class DataApiTests
{
    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    [Fact]
    public async Task Restoring_an_old_backup_turns_monthly_goals_into_every_day_habits()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");

        // Shape of a backup from the old app: habits have "goal", not "days".
        var res = await c.PutAsync("/api/data", Json("""
            {
              "habits": [ { "id": "h1", "emoji": "water", "name": "Water", "goal": 20, "order": 0 } ],
              "checks": [ "h1|2026-12-01", "h1|2026-12-01" ],
              "settings": { "theme": "dark" }
            }
            """));
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);

        var data = await c.GetFromJsonAsync<StoredDataDto>("/api/data");
        var habit = Assert.Single(data!.Habits);
        Assert.Equal([0, 1, 2, 3, 4, 5, 6], habit.Days);
        Assert.Equal(["h1|2026-12-01"], data.Checks); // duplicate dropped
        Assert.Equal("dark", data.Settings!.Value.GetProperty("theme").GetString());
    }

    [Fact]
    public async Task Restoring_keeps_weekdays_and_archived_habits()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");

        var res = await c.PutAsync("/api/data", Json("""
            {
              "habits": [ { "id": "gym", "name": "Gym", "days": [1, 3], "order": 0, "archivedAt": "2026-12-01T00:00:00Z" } ],
              "checks": [ "gym|2026-11-30" ],
              "settings": {}
            }
            """));
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);

        var habit = Assert.Single((await c.GetFromJsonAsync<StoredDataDto>("/api/data"))!.Habits);
        Assert.Equal([1, 3], habit.Days);
        Assert.NotNull(habit.ArchivedAt);
    }

    [Fact]
    public async Task Restoring_rejects_future_ticks_and_unknown_habits()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");

        var res = await c.PutAsync("/api/data", Json("""
            {
              "habits": [ { "id": "h1", "name": "Water", "order": 0 } ],
              "checks": [ "h1|2027-06-01", "nope|2026-12-01" ],
              "settings": {}
            }
            """));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
