using System.Net;
using System.Net.Http.Json;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Tests.Infrastructure;

namespace HabitTracker.Api.Tests;

public class HabitsApiTests
{
    private static async Task<HabitDto> CreateAsync(HttpClient c, object body)
    {
        var res = await c.PostAsJsonAsync("/api/habits", body);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<HabitDto>())!;
    }

    private static async Task<List<HabitDto>> ListAsync(HttpClient c, bool includeArchived = false) =>
        (await c.GetFromJsonAsync<List<HabitDto>>($"/api/habits?includeArchived={includeArchived}"))!;

    [Fact]
    public async Task Requests_without_sign_in_are_rejected()
    {
        using var api = new ApiFactory();
        var res = await api.CreateClient().GetAsync("/api/habits");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Create_defaults_to_every_day_and_generates_an_id()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");

        var habit = await CreateAsync(c, new { name = "  Water Intake ", emoji = "water" });

        Assert.StartsWith("h", habit.Id);
        Assert.Equal("Water Intake", habit.Name);
        Assert.Equal([0, 1, 2, 3, 4, 5, 6], habit.Days);
        Assert.Null(habit.ArchivedAt);
    }

    [Fact]
    public async Task Create_with_weekdays_and_list_in_order()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");

        await CreateAsync(c, new { id = "gym", name = "Gym", days = new[] { 1, 3, 5 } });
        await CreateAsync(c, new { id = "read", name = "Reading" });

        var list = await ListAsync(c);
        Assert.Equal(["gym", "read"], list.Select(h => h.Id));
        Assert.Equal([1, 3, 5], list[0].Days);
        Assert.Equal(1, list[1].Order);
    }

    [Theory]
    [InlineData("""{ "name": "" }""")]
    [InlineData("""{ "name": "Gym", "days": [] }""")]
    [InlineData("""{ "name": "Gym", "days": [7] }""")]
    [InlineData("""{ "id": "bad id", "name": "Gym" }""")]
    public async Task Create_rejects_invalid_habits(string json)
    {
        using var api = new ApiFactory();
        var res = await (await api.ClientFor("alice")).PostAsync("/api/habits",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Create_rejects_a_duplicate_id()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");
        await CreateAsync(c, new { id = "gym", name = "Gym" });

        var res = await c.PostAsJsonAsync("/api/habits", new { id = "GYM", name = "Gym again" });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Edit_changes_only_the_fields_sent()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");
        await CreateAsync(c, new { id = "gym", name = "Gym", emoji = "fire" });

        var res = await c.PutAsJsonAsync("/api/habits/gym", new { days = new[] { 0, 6 } });
        var habit = await res.Content.ReadFromJsonAsync<HabitDto>();

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("Gym", habit!.Name);
        Assert.Equal("fire", habit.Emoji);
        Assert.Equal([0, 6], habit.Days);
    }

    [Fact]
    public async Task Delete_archives_the_habit_and_keeps_its_history()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");
        await CreateAsync(c, new { id = "gym", name = "Gym" });
        await c.TickAsync("gym", "2026-12-20");

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync("/api/habits/gym")).StatusCode);

        Assert.Empty(await ListAsync(c));
        var archived = Assert.Single(await ListAsync(c, includeArchived: true));
        Assert.NotNull(archived.ArchivedAt);

        var data = await c.GetFromJsonAsync<StoredDataDto>("/api/data");
        Assert.Contains("gym|2026-12-20", data!.Checks);
    }

    [Fact]
    public async Task Archived_habits_cannot_be_edited_or_ticked()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");
        await CreateAsync(c, new { id = "gym", name = "Gym" });
        await c.DeleteAsync("/api/habits/gym");

        Assert.Equal(HttpStatusCode.Conflict, (await c.PutAsJsonAsync("/api/habits/gym", new { name = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await c.TickAsync("gym", "2026-12-21")).StatusCode);
    }

    [Fact]
    public async Task Reorder_sets_the_display_order()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");
        await CreateAsync(c, new { id = "a", name = "A" });
        await CreateAsync(c, new { id = "b", name = "B" });
        await CreateAsync(c, new { id = "c", name = "C" });

        var res = await c.PutAsJsonAsync("/api/habits/order", new { ids = new[] { "c", "a", "b" } });

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Equal(["c", "a", "b"], (await ListAsync(c)).Select(h => h.Id));
    }

    [Fact]
    public async Task Users_cannot_see_or_change_each_others_habits()
    {
        using var api = new ApiFactory();
        await CreateAsync(await api.ClientFor("alice"), new { id = "gym", name = "Gym" });
        var bob = await api.ClientFor("bob");

        Assert.Empty(await ListAsync(bob, includeArchived: true));
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PutAsJsonAsync("/api/habits/gym", new { name = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync("/api/habits/gym")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.TickAsync("gym", "2026-12-21")).StatusCode);
    }
}
