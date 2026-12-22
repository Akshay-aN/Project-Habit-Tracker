using System.Net;
using System.Net.Http.Json;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Models;
using HabitTracker.Api.Tests.Infrastructure;

namespace HabitTracker.Api.Tests;

public class AdminApiTests
{
    private const string OwnerEmail = "owner@test.local";
    private const string OwnerPassword = "owner-pass1";

    private static ApiFactory NewApi() => new(new() { ["Admin:Email"] = OwnerEmail, ["Admin:Password"] = OwnerPassword });

    private static Task<HttpClient> AdminAsync(ApiFactory api) => api.SignInAs(OwnerEmail, OwnerPassword);

    private static async Task<AdminUserDto> FindAsync(HttpClient admin, string email) =>
        (await admin.GetFromJsonAsync<List<AdminUserDto>>("/api/admin/users"))!.Single(u => u.Email == email);

    private static async Task<HttpStatusCode> LoginStatusAsync(ApiFactory api, string email, string password = ApiFactory.Password)
    {
        var c = await api.AnonymousClient();
        return (await c.PostAsJsonAsync("/api/auth/login", new { email, password })).StatusCode;
    }

    [Fact]
    public async Task Admin_routes_are_for_admins_only()
    {
        using var api = NewApi();
        var alice = await api.ClientFor("alice");
        var anon = await api.AnonymousClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await alice.GetAsync("/api/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await alice.GetAsync("/api/admin/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/admin/users")).StatusCode);
    }

    [Fact]
    public async Task List_shows_each_users_roles_and_usage()
    {
        using var api = NewApi();
        var alice = await api.ClientFor("alice");
        await alice.PostAsJsonAsync("/api/habits", new { id = "read", name = "Read" });
        await alice.TickAsync("read", "2026-12-21");
        var admin = await AdminAsync(api);

        var a = await FindAsync(admin, "alice@test.local");
        Assert.Equal([Roles.User], a.Roles);
        Assert.Equal((1, 1, "2026-12-21", 1), (a.Habits, a.Ticks, a.LastTick, a.Sessions));
        Assert.False(a.Deactivated);
        Assert.Equal([Roles.Admin, Roles.User], (await FindAsync(admin, OwnerEmail)).Roles);
    }

    [Fact]
    public async Task Create_a_user_who_can_then_sign_in()
    {
        using var api = NewApi();
        var admin = await AdminAsync(api);

        var res = await admin.PostAsJsonAsync("/api/admin/users", new { email = "bob@test.local", password = "bob-pass1", displayName = "Bob", admin = true });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var bob = (await res.Content.ReadFromJsonAsync<AdminUserDto>())!;
        Assert.Equal("Bob", bob.DisplayName);
        Assert.Equal([Roles.Admin, Roles.User], bob.Roles);
        Assert.Equal(HttpStatusCode.OK, await LoginStatusAsync(api, "bob@test.local", "bob-pass1"));

        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/admin/users", new { email = "BOB@test.local", password = "bob-pass1" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/admin/users", new { email = "weak@test.local", password = "short" })).StatusCode);
    }

    [Fact]
    public async Task Edit_email_and_name()
    {
        using var api = NewApi();
        await api.ClientFor("alice");
        await api.ClientFor("carol");
        var admin = await AdminAsync(api);
        var alice = await FindAsync(admin, "alice@test.local");

        var res = await admin.PutAsJsonAsync($"/api/admin/users/{alice.Id}", new { email = "alice.new@test.local", displayName = "Alice" });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var edited = (await res.Content.ReadFromJsonAsync<AdminUserDto>())!;
        Assert.Equal(("alice.new@test.local", "Alice"), (edited.Email, edited.DisplayName));
        Assert.Equal(HttpStatusCode.OK, await LoginStatusAsync(api, "alice.new@test.local"));

        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PutAsJsonAsync($"/api/admin/users/{alice.Id}", new { email = "carol@test.local" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.PutAsJsonAsync("/api/admin/users/no-such-user", new { displayName = "x" })).StatusCode);
    }

    [Fact]
    public async Task Deactivate_ends_sessions_and_blocks_sign_in_until_reactivated()
    {
        using var api = NewApi();
        var alice = await api.ClientFor("alice");
        var admin = await AdminAsync(api);
        var id = (await FindAsync(admin, "alice@test.local")).Id;

        var res = await admin.PostAsync($"/api/admin/users/{id}/deactivate", null);
        Assert.True((await res.Content.ReadFromJsonAsync<AdminUserDto>())!.Deactivated);
        Assert.Equal(HttpStatusCode.Unauthorized, (await alice.GetAsync("/api/habits")).StatusCode);

        var login = await (await api.AnonymousClient()).PostAsJsonAsync("/api/auth/login", new { email = "alice@test.local", password = ApiFactory.Password });
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Contains("deactivated", await login.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/admin/users/{id}/activate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await LoginStatusAsync(api, "alice@test.local"));
    }

    [Fact]
    public async Task Admins_cannot_lock_themselves_out()
    {
        using var api = NewApi();
        var admin = await AdminAsync(api);
        var me = await FindAsync(admin, OwnerEmail);

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/admin/users/{me.Id}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/admin/users/{me.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync($"/api/admin/users/{me.Id}/role", new { admin = false })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/admin/users")).StatusCode);
    }

    [Fact]
    public async Task Reset_password_ends_sessions_and_replaces_the_password()
    {
        using var api = NewApi();
        var alice = await api.ClientFor("alice");
        var admin = await AdminAsync(api);
        var id = (await FindAsync(admin, "alice@test.local")).Id;

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync($"/api/admin/users/{id}/reset-password", new { password = "short" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await admin.PostAsJsonAsync($"/api/admin/users/{id}/reset-password", new { password = "new-pass1" })).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await alice.GetAsync("/api/habits")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginStatusAsync(api, "alice@test.local"));
        Assert.Equal(HttpStatusCode.OK, await LoginStatusAsync(api, "alice@test.local", "new-pass1"));
    }

    [Fact]
    public async Task Role_changes_apply_at_once()
    {
        using var api = NewApi();
        var alice = await api.ClientFor("alice");
        var admin = await AdminAsync(api);
        var id = (await FindAsync(admin, "alice@test.local")).Id;

        var promoted = await admin.PutAsJsonAsync($"/api/admin/users/{id}/role", new { admin = true });
        Assert.Equal([Roles.Admin, Roles.User], (await promoted.Content.ReadFromJsonAsync<AdminUserDto>())!.Roles);
        Assert.Equal(HttpStatusCode.Unauthorized, (await alice.GetAsync("/api/habits")).StatusCode); // old sign-in ended

        var aliceAdmin = await api.SignInAs("alice@test.local");
        Assert.Equal(HttpStatusCode.OK, (await aliceAdmin.GetAsync("/api/admin/users")).StatusCode);

        await admin.PutAsJsonAsync($"/api/admin/users/{id}/role", new { admin = false });
        Assert.Equal(HttpStatusCode.Unauthorized, (await aliceAdmin.GetAsync("/api/admin/users")).StatusCode);
        var aliceAgain = await api.SignInAs("alice@test.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await aliceAgain.GetAsync("/api/admin/users")).StatusCode);
    }

    [Fact]
    public async Task Delete_removes_the_account_and_all_its_data()
    {
        using var api = NewApi();
        var alice = await api.ClientFor("alice");
        await alice.PostAsJsonAsync("/api/habits", new { id = "read", name = "Read" });
        await alice.TickAsync("read", "2026-12-21");
        await alice.PutAsJsonAsync("/api/settings/time-zone", new { timeZone = "Asia/Kolkata" });
        var bob = await api.ClientFor("bob");
        await bob.PostAsJsonAsync("/api/habits", new { id = "read", name = "Read" });
        await bob.TickAsync("read", "2026-12-21");
        var admin = await AdminAsync(api);
        var id = (await FindAsync(admin, "alice@test.local")).Id;

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/users/{id}")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await alice.GetAsync("/api/habits")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginStatusAsync(api, "alice@test.local"));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/admin/users/{id}")).StatusCode);
        var dash = (await admin.GetFromJsonAsync<AdminDashboardDto>("/api/admin/dashboard"))!;
        Assert.Equal(1, dash.Usage.Ticks); // bob's tick stays
        Assert.DoesNotContain(dash.Users, u => u.Id == id);

        // The email can be registered again, with a clean account.
        var again = await api.ClientFor("alice");
        Assert.Empty((await again.GetFromJsonAsync<List<HabitDto>>("/api/habits"))!);
    }

    [Fact]
    public async Task User_detail_includes_habits_progress_and_stats()
    {
        using var api = NewApi();
        var alice = await api.ClientFor("alice");
        await alice.PostAsJsonAsync("/api/habits", new { id = "read", name = "Read" });
        await alice.PostAsJsonAsync("/api/habits", new { id = "old", name = "Old" });
        await alice.DeleteAsync("/api/habits/old");
        foreach (var d in new[] { "2026-12-20", "2026-12-21", "2026-12-22" })
            await alice.TickAsync("read", d);
        var admin = await AdminAsync(api);
        var id = (await FindAsync(admin, "alice@test.local")).Id;

        var detail = (await admin.GetFromJsonAsync<AdminUserDetailDto>($"/api/admin/users/{id}"))!;

        Assert.Equal(["read", "old"], detail.Habits.Select(h => h.Id)); // archived last
        Assert.Contains(detail.Progress.Badges, b => b is { Id: "streak-read-3", Earned: true });
        Assert.Equal(new TallyDto(3, 3, 1), detail.Stats.AllTime);
    }

    [Fact]
    public async Task Dashboard_reports_usage_and_each_users_progress()
    {
        using var api = NewApi();
        var alice = await api.ClientFor("alice");
        await alice.PostAsJsonAsync("/api/habits", new { id = "read", name = "Read" });
        foreach (var d in new[] { "2026-12-19", "2026-12-21", "2026-12-22" })
            await alice.TickAsync("read", d); // read counts from the 19th: 3 of 4 days
        await api.ClientFor("bob");
        var admin = await AdminAsync(api);
        var bobId = (await FindAsync(admin, "bob@test.local")).Id;
        await admin.PostAsync($"/api/admin/users/{bobId}/deactivate", null);

        var dash = (await admin.GetFromJsonAsync<AdminDashboardDto>("/api/admin/dashboard"))!;

        Assert.Equal("2026-12-22", dash.Today);
        Assert.Equal((3, 1, 1, 3, 1, 1, 3), (dash.Usage.Users, dash.Usage.Admins, dash.Usage.Deactivated,
            dash.Usage.NewUsersLast30Days, dash.Usage.ActiveUsersLast7Days, dash.Usage.Habits, dash.Usage.Ticks));
        Assert.Equal(30, dash.Usage.Last30Days.Count);
        Assert.Equal(new DailyCountDto("2026-12-22", 1, 1), dash.Usage.Last30Days[^1]);

        var a = dash.Users.Single(u => u.Email == "alice@test.local");
        Assert.Equal(new TallyDto(3, 4, 0.75), a.AllTime);
        Assert.Equal((2, 2, 3, "2026-12-22"), (a.BestCurrentStreak, a.PerfectDayStreak, a.TicksLast30Days, a.LastTick));
        Assert.Equal(2, a.BadgesEarned); // First Step, Perfect Day
        Assert.Equal(14, a.BadgesTotal);
        Assert.True(dash.Users.Single(u => u.Id == bobId).Deactivated);
    }

    [Fact]
    public async Task Admin_changes_need_the_csrf_token()
    {
        using var api = NewApi();
        await api.ClientFor("alice");
        var admin = await AdminAsync(api);
        var id = (await FindAsync(admin, "alice@test.local")).Id;
        admin.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"/api/admin/users/{id}")).StatusCode);
    }
}
