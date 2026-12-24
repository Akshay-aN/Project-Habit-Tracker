using System.Net.Http.Json;
using HabitTracker.Api.Auth;
using HabitTracker.Api.Dtos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace HabitTracker.Api.Tests.Infrastructure;

/// <summary>A clock the tests can set.</summary>
public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>
/// Runs the real API in memory with a fresh SQLite file and a fixed clock.
/// Sign-in is real: clients register, keep the session cookie and send the CSRF token.
/// </summary>
public sealed class ApiFactory(Dictionary<string, string>? settings = null, Action<IServiceCollection>? services = null) : WebApplicationFactory<Program>
{
    public const string Password = "habits2026";

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"habittracker-test-{Guid.NewGuid():N}.db");

    /// <summary>Starts at Tuesday 2026-12-22 10:00 UTC.</summary>
    public FixedTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:Sqlite", $"Data Source={_dbPath}");
        foreach (var (key, value) in settings ?? [])
            builder.UseSetting(key, value);

        builder.ConfigureTestServices(s =>
        {
            s.AddSingleton<TimeProvider>(Time);
            services?.Invoke(s);
        });
    }

    /// <summary>A client with cookies, holding a CSRF token, not signed in.</summary>
    public async Task<HttpClient> AnonymousClient()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });
        var csrf = await client.GetFromJsonAsync<CsrfDto>("/api/auth/csrf");
        client.UseCsrf(csrf!.Token);
        return client;
    }

    /// <summary>Registers <paramref name="user"/>@test.local and returns a client signed in as them.</summary>
    public async Task<HttpClient> ClientFor(string user)
    {
        var client = await AnonymousClient();
        var res = await client.PostAsJsonAsync("/api/auth/register", new { email = $"{user}@test.local", password = Password });
        res.EnsureSuccessStatusCode();
        client.UseCsrf((await res.Content.ReadFromJsonAsync<AuthResultDto>())!.CsrfToken);
        return client;
    }

    /// <summary>Signs in an existing account on a new client (a second device).</summary>
    public async Task<HttpClient> SignInAs(string email, string password = Password)
    {
        var client = await AnonymousClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        res.EnsureSuccessStatusCode();
        client.UseCsrf((await res.Content.ReadFromJsonAsync<AuthResultDto>())!.CsrfToken);
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        try { File.Delete(_dbPath); } catch (IOException) { }
    }
}

public static class HttpExtensions
{
    public static void UseCsrf(this HttpClient c, string token)
    {
        c.DefaultRequestHeaders.Remove(AuthSetup.CsrfHeader);
        c.DefaultRequestHeaders.Add(AuthSetup.CsrfHeader, token);
    }

    public static Task<HttpResponseMessage> TickAsync(this HttpClient c, string habitId, string date, bool done = true) =>
        c.PutAsJsonAsync($"/api/checks/{habitId}/{date}", new { done });
}
