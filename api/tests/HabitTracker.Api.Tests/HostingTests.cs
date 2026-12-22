using System.Net;
using HabitTracker.Api.Tests.Infrastructure;

namespace HabitTracker.Api.Tests;

/// <summary>Production hosting: the API serves the built web app from wwwroot on the same address.</summary>
public sealed class HostingTests : IDisposable
{
    private readonly string _webRoot = Directory.CreateTempSubdirectory("habittracker-wwwroot-").FullName;

    public HostingTests()
    {
        File.WriteAllText(Path.Combine(_webRoot, "index.html"), "<!doctype html><title>Habit Tracker</title>");
        Directory.CreateDirectory(Path.Combine(_webRoot, "assets"));
        File.WriteAllText(Path.Combine(_webRoot, "assets", "main-abc123.js"), "console.log(1)");
    }

    private ApiFactory NewApi() => new(new() { ["webroot"] = _webRoot });

    [Fact]
    public async Task Health_check_needs_no_sign_in()
    {
        using var api = NewApi();
        var res = await api.CreateClient().GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("ok", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_web_app_is_served_at_the_root_and_for_unknown_paths()
    {
        using var api = NewApi();
        var c = api.CreateClient();

        foreach (var path in new[] { "/", "/some/page" })
        {
            var res = await c.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            Assert.Contains("Habit Tracker", await res.Content.ReadAsStringAsync());
            Assert.Equal("no-cache", res.Headers.CacheControl?.ToString());
        }
    }

    [Fact]
    public async Task Hashed_assets_are_cached_for_a_year()
    {
        using var api = NewApi();
        var res = await api.CreateClient().GetAsync("/assets/main-abc123.js");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("immutable", res.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Unknown_api_routes_are_a_json_404_not_the_web_app()
    {
        using var api = NewApi();
        var res = await (await api.AnonymousClient()).GetAsync("/api/no-such-route");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
    }

    public void Dispose()
    {
        try { Directory.Delete(_webRoot, recursive: true); } catch (IOException) { }
    }
}
