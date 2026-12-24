using System.Net;
using System.Net.Http.Json;
using HabitTracker.Api.Auth;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Data;

/// <summary>
/// Every account and all their data: what GET /api/admin/export returns and the local sync imports.
/// Includes password hashes, so the same accounts sign in locally. Not included: sign-in sessions,
/// the cookie encryption keys and the push devices and keys, which belong to each server (a local
/// copy must not send people reminders).
/// </summary>
public record DataSnapshot(
    int Version,
    DateTimeOffset ExportedAt,
    List<AppUser> Users,
    List<IdentityRole> Roles,
    List<IdentityUserRole<string>> UserRoles,
    List<IdentityUserClaim<string>> UserClaims,
    List<IdentityUserLogin<string>> UserLogins,
    List<IdentityUserToken<string>> UserTokens,
    List<IdentityRoleClaim<string>> RoleClaims,
    List<Habit> Habits,
    List<Check> Checks,
    List<UserSettings> Settings);

/// <summary>
/// One-way sync from the live app down to the local database, for local development.
/// When Sync:From, Sync:Email and Sync:Password are set (user secrets) and the app runs in
/// Development, each start signs in to the live app as an admin, downloads everything and
/// replaces the local data with it. Local changes are never sent back.
/// </summary>
public static class CloudSync
{
    public const int SnapshotVersion = 1;

    public static bool IsConfigured(IConfiguration config) =>
        !string.IsNullOrWhiteSpace(config["Sync:From"]);

    /// <summary>Runs the sync at start-up. A failure is logged and the app starts with the local data it has.</summary>
    public static async Task RunAsync(IServiceProvider services, IConfiguration config)
    {
        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(CloudSync));
        var from = config["Sync:From"]!.TrimEnd('/');
        var email = config["Sync:Email"];
        var password = config["Sync:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            log.LogWarning("Sync skipped: Sync:From is set but Sync:Email or Sync:Password is not.");
            return;
        }

        try
        {
            log.LogInformation("Sync: downloading data from {From} (the first request can take a minute while it wakes up)...", from);
            using var http = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer() })
            {
                BaseAddress = new Uri(from + "/"),
                Timeout = TimeSpan.FromMinutes(3),
            };
            var snapshot = await PullAsync(http, email, password);

            await using var scope = services.CreateAsyncScope();
            await ImportAsync(scope.ServiceProvider.GetRequiredService<AppDb>(), snapshot);
            log.LogInformation("Sync: local data replaced with {Users} users, {Habits} habits and {Checks} ticks from {From} (exported {At:u}).",
                snapshot.Users.Count, snapshot.Habits.Count, snapshot.Checks.Count, from, snapshot.ExportedAt);
        }
        catch (Exception e)
        {
            log.LogWarning(e, "Sync from {From} failed; starting with the local data unchanged.", from);
        }
    }

    /// <summary>Signs in to the live API (cookies on <paramref name="http"/>), downloads the snapshot and signs out.</summary>
    public static async Task<DataSnapshot> PullAsync(HttpClient http, string email, string password, CancellationToken ct = default)
    {
        var csrf = await http.GetFromJsonAsync<CsrfDto>("api/auth/csrf", ct)
            ?? throw new InvalidOperationException("No CSRF token from the live app.");

        using var login = new HttpRequestMessage(HttpMethod.Post, "api/auth/login") { Content = JsonContent.Create(new { email, password }) };
        login.Headers.Add(AuthSetup.CsrfHeader, csrf.Token);
        using var loginRes = await http.SendAsync(login, ct);
        if (!loginRes.IsSuccessStatusCode)
            throw new InvalidOperationException(
                $"Signing in to the live app as {email} failed ({(int)loginRes.StatusCode}). Check Sync:Email and Sync:Password.");
        var signedIn = await loginRes.Content.ReadFromJsonAsync<AuthResultDto>(ct);

        try
        {
            using var res = await http.GetAsync("api/admin/export", ct);
            if (res.StatusCode == HttpStatusCode.Forbidden)
                throw new InvalidOperationException($"{email} is not an admin on the live app; only admins can export.");
            res.EnsureSuccessStatusCode();
            var snapshot = await res.Content.ReadFromJsonAsync<DataSnapshot>(ct)
                ?? throw new InvalidOperationException("The export was empty.");
            if (snapshot.Version != SnapshotVersion)
                throw new InvalidOperationException(
                    $"The live app exports version {snapshot.Version}; this one reads version {SnapshotVersion}. Update the local code.");
            return snapshot;
        }
        finally
        {
            // End the session on the live app rather than leave it until it expires.
            using var logout = new HttpRequestMessage(HttpMethod.Post, "api/auth/logout");
            logout.Headers.Add(AuthSetup.CsrfHeader, signedIn?.CsrfToken ?? csrf.Token);
            try { using var _ = await http.SendAsync(logout, CancellationToken.None); } catch (HttpRequestException) { }
        }
    }

    /// <summary>Reads everything for GET /api/admin/export.</summary>
    public static async Task<DataSnapshot> ExportAsync(AppDb db, TimeProvider time) => new(
        SnapshotVersion,
        time.GetUtcNow(),
        await db.Users.AsNoTracking().OrderBy(u => u.Id).ToListAsync(),
        await db.Roles.AsNoTracking().ToListAsync(),
        await db.UserRoles.AsNoTracking().ToListAsync(),
        await db.UserClaims.AsNoTracking().ToListAsync(),
        await db.UserLogins.AsNoTracking().ToListAsync(),
        await db.UserTokens.AsNoTracking().ToListAsync(),
        await db.RoleClaims.AsNoTracking().ToListAsync(),
        await db.Habits.AsNoTracking().ToListAsync(),
        await db.Checks.AsNoTracking().ToListAsync(),
        await db.Settings.AsNoTracking().ToListAsync());

    /// <summary>
    /// Replaces every account and all data in <paramref name="db"/> with the snapshot, in one transaction.
    /// Local sessions and push devices are deleted (they belonged to the replaced accounts); cookie keys are kept.
    /// </summary>
    public static async Task ImportAsync(AppDb db, DataSnapshot s)
    {
        // Claim ids are generated by the database; let it number the copies.
        foreach (var c in s.UserClaims) c.Id = 0;
        foreach (var c in s.RoleClaims) c.Id = 0;

        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync();

            await db.Checks.ExecuteDeleteAsync();
            await db.Habits.ExecuteDeleteAsync();
            await db.Settings.ExecuteDeleteAsync();
            await db.Sessions.ExecuteDeleteAsync();
            await db.PushDevices.ExecuteDeleteAsync();
            await db.UserRoles.ExecuteDeleteAsync();
            await db.UserClaims.ExecuteDeleteAsync();
            await db.UserLogins.ExecuteDeleteAsync();
            await db.UserTokens.ExecuteDeleteAsync();
            await db.RoleClaims.ExecuteDeleteAsync();
            await db.Users.ExecuteDeleteAsync();
            await db.Roles.ExecuteDeleteAsync();

            db.Roles.AddRange(s.Roles);
            db.Users.AddRange(s.Users);
            db.UserRoles.AddRange(s.UserRoles);
            db.UserClaims.AddRange(s.UserClaims);
            db.UserLogins.AddRange(s.UserLogins);
            db.UserTokens.AddRange(s.UserTokens);
            db.RoleClaims.AddRange(s.RoleClaims);
            db.Habits.AddRange(s.Habits);
            db.Checks.AddRange(s.Checks);
            db.Settings.AddRange(s.Settings);
            await db.SaveChangesAsync();

            await tx.CommitAsync();
            db.ChangeTracker.Clear();
        });
    }
}
