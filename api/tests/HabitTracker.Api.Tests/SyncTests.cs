using System.Net;
using System.Net.Http.Json;
using HabitTracker.Api.Data;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Models;
using HabitTracker.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace HabitTracker.Api.Tests;

/// <summary>GET /api/admin/export and the one-way sync that copies it into a local database.</summary>
public class SyncTests
{
    private const string OwnerEmail = "owner@test.local";
    private const string OwnerPassword = "owner-pass1";

    private static ApiFactory NewLive() => new(new() { ["Admin:Email"] = OwnerEmail, ["Admin:Password"] = OwnerPassword });

    private static HttpClient CookieClient(ApiFactory api) =>
        api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });

    [Fact]
    public async Task Export_is_for_admins_only()
    {
        using var live = NewLive();
        var alice = await live.ClientFor("alice");
        var anon = await live.AnonymousClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await alice.GetAsync("/api/admin/export")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/admin/export")).StatusCode);

        var admin = await live.SignInAs(OwnerEmail, OwnerPassword);
        var res = await admin.GetAsync("/api/admin/export");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("no-store", res.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Sync_replaces_the_local_data_with_the_live_data()
    {
        using var live = NewLive();
        var alice = await live.ClientFor("alice");
        await alice.PostAsJsonAsync("/api/habits", new { id = "read", name = "Read", days = new[] { 1, 2, 3, 4, 5 } });
        await alice.PostAsJsonAsync("/api/habits", new { id = "walk", name = "Walk" });
        await alice.TickAsync("read", "2026-12-21");
        await alice.TickAsync("walk", "2026-12-20");
        await alice.PutAsJsonAsync("/api/settings", new { theme = "dark" });
        await alice.PutAsJsonAsync("/api/settings/time-zone", new { timeZone = "Asia/Kolkata" });
        await alice.DeleteAsync("/api/habits/walk"); // archived: kept with its tick
        await live.ClientFor("bob");
        var admin = await live.SignInAs(OwnerEmail, OwnerPassword);
        var bob = (await admin.GetFromJsonAsync<List<AdminUserDto>>("/api/admin/users"))!.Single(u => u.Email == "bob@test.local");
        (await admin.PostAsync($"/api/admin/users/{bob.Id}/deactivate", null)).EnsureSuccessStatusCode();

        // The local copy has its own data, which the sync throws away.
        using var local = new ApiFactory();
        var stale = await local.ClientFor("stale");

        var snapshot = await CloudSync.PullAsync(CookieClient(live), OwnerEmail, OwnerPassword);
        await using (var scope = local.Services.CreateAsyncScope())
            await CloudSync.ImportAsync(scope.ServiceProvider.GetRequiredService<AppDb>(), snapshot);

        // Same accounts and passwords; data and roles came across.
        var a = await local.SignInAs("alice@test.local");
        var data = (await a.GetFromJsonAsync<StoredDataDto>("/api/data"))!;
        Assert.Equal(["read", "walk"], data.Habits.Select(h => h.Id).Order());
        Assert.Equal([1, 2, 3, 4, 5], data.Habits.Single(h => h.Id == "read").Days);
        Assert.NotNull(data.Habits.Single(h => h.Id == "walk").ArchivedAt);
        Assert.Equal(["read|2026-12-21", "walk|2026-12-20"], data.Checks.Order());
        Assert.Equal("dark", data.Settings!.Value.GetProperty("theme").GetString());
        Assert.Equal("Asia/Kolkata", data.TimeZone);

        var localAdmin = await local.SignInAs(OwnerEmail, OwnerPassword);
        Assert.Equal(HttpStatusCode.OK, (await localAdmin.GetAsync("/api/admin/users")).StatusCode);

        // Bob stays deactivated; the local-only account and its session are gone.
        var bobLogin = await (await local.AnonymousClient()).PostAsJsonAsync("/api/auth/login", new { email = "bob@test.local", password = ApiFactory.Password });
        Assert.Equal(HttpStatusCode.Forbidden, bobLogin.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stale.GetAsync("/api/habits")).StatusCode);
        var staleLogin = await (await local.AnonymousClient()).PostAsJsonAsync("/api/auth/login", new { email = "stale@test.local", password = ApiFactory.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, staleLogin.StatusCode);
    }

    [Fact]
    public async Task Pull_signs_out_of_the_live_app_afterwards()
    {
        using var live = NewLive();
        await CloudSync.PullAsync(CookieClient(live), OwnerEmail, OwnerPassword);

        await using var scope = live.Services.CreateAsyncScope();
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<AppDb>().Sessions.CountAsync());
    }

    [Fact]
    public async Task Pull_explains_a_wrong_password_or_a_non_admin()
    {
        using var live = NewLive();
        await live.ClientFor("alice");

        var wrong = await Assert.ThrowsAsync<InvalidOperationException>(() => CloudSync.PullAsync(CookieClient(live), OwnerEmail, "not-it-123"));
        Assert.Contains("Sync:Email and Sync:Password", wrong.Message);
        var notAdmin = await Assert.ThrowsAsync<InvalidOperationException>(() => CloudSync.PullAsync(CookieClient(live), "alice@test.local", ApiFactory.Password));
        Assert.Contains("not an admin", notAdmin.Message);
    }

    [Fact]
    public void A_migration_lock_left_by_a_stopped_start_is_removed()
    {
        var path = Path.Combine(Path.GetTempPath(), $"habittracker-lock-{Guid.NewGuid():N}.db");
        try
        {
            using var db = new SqliteAppDb(new DbContextOptionsBuilder<SqliteAppDb>().UseSqlite($"Data Source={path}").Options);
            SqliteSetup.ClearLeftoverMigrationLock(db, TimeProvider.System, NullLogger.Instance); // a new file is fine
            db.Database.Migrate();
            var old = DateTimeOffset.UtcNow - SqliteSetup.MigrationLockMax - TimeSpan.FromSeconds(1);
            db.Database.ExecuteSqlRaw("INSERT INTO __EFMigrationsLock VALUES (1, {0})", old);

            SqliteSetup.ClearLeftoverMigrationLock(db, TimeProvider.System, NullLogger.Instance);

            Assert.Equal(0, db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM __EFMigrationsLock").Single());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public void A_sqlite_file_made_without_migrations_is_rejected_with_a_clear_message()
    {
        var path = Path.Combine(Path.GetTempPath(), $"habittracker-legacy-{Guid.NewGuid():N}.db");
        try
        {
            using (var db = new SqliteAppDb(new DbContextOptionsBuilder<SqliteAppDb>().UseSqlite($"Data Source={path}").Options))
            {
                db.Database.EnsureCreated();
                var e = Assert.Throws<InvalidOperationException>(() => SqliteSetup.RejectUnmigratedFile(db));
                Assert.Contains("older version", e.Message);
            }
            using (var fresh = new SqliteAppDb(new DbContextOptionsBuilder<SqliteAppDb>().UseSqlite($"Data Source={path}.new").Options))
                SqliteSetup.RejectUnmigratedFile(fresh); // an empty file is fine
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
            File.Delete(path + ".new");
        }
    }
}
