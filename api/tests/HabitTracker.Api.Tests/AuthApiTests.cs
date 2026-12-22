using System.Net;
using System.Net.Http.Json;
using HabitTracker.Api.Auth;
using HabitTracker.Api.Data;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Models;
using HabitTracker.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HabitTracker.Api.Tests;

public class AuthApiTests
{
    /// <summary>Direct database access, for checking what the API stored.</summary>
    private sealed class Db(ApiFactory api) : IAsyncDisposable
    {
        private readonly AsyncServiceScope _scope = api.Services.CreateAsyncScope();
        public AppDb Context => _scope.ServiceProvider.GetRequiredService<AppDb>();
        public ValueTask DisposeAsync() => _scope.DisposeAsync();
    }

    [Fact]
    public async Task Register_signs_in_with_the_User_role()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");

        var me = await c.GetFromJsonAsync<AuthUserDto>("/api/auth/me");

        Assert.Equal("alice@test.local", me!.Email);
        Assert.Equal([Roles.User], me.Roles);
    }

    [Fact]
    public async Task Register_rejects_a_duplicate_email_and_weak_passwords()
    {
        using var api = new ApiFactory();
        await api.ClientFor("alice");
        var c = await api.AnonymousClient();

        var duplicate = await c.PostAsJsonAsync("/api/auth/register", new { email = "ALICE@test.local", password = ApiFactory.Password });
        var weak = await c.PostAsJsonAsync("/api/auth/register", new { email = "bob@test.local", password = "short" });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
    }

    [Fact]
    public async Task Login_with_the_right_password_works_and_the_wrong_one_does_not()
    {
        using var api = new ApiFactory();
        await api.ClientFor("alice");
        var c = await api.AnonymousClient();

        var wrong = await c.PostAsJsonAsync("/api/auth/login", new { email = "alice@test.local", password = "wrong-pass1" });
        var unknown = await c.PostAsJsonAsync("/api/auth/login", new { email = "nobody@test.local", password = ApiFactory.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);

        var second = await api.SignInAs("alice@test.local");
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        using var api = new ApiFactory();
        await api.ClientFor("alice");
        var c = await api.AnonymousClient();

        for (var i = 0; i < 5; i++)
            await c.PostAsJsonAsync("/api/auth/login", new { email = "alice@test.local", password = "wrong-pass1" });
        var res = await c.PostAsJsonAsync("/api/auth/login", new { email = "alice@test.local", password = ApiFactory.Password });

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Sessions_are_stored_in_the_database_and_end_on_logout()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");
        await using (var db = new Db(api))
            Assert.Equal(1, await db.Context.Sessions.CountAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsync("/api/auth/logout", null)).StatusCode);

        await using (var db = new Db(api))
            Assert.Equal(0, await db.Context.Sessions.CountAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Logout_all_ends_the_sessions_on_every_device()
    {
        using var api = new ApiFactory();
        var phone = await api.ClientFor("alice");
        var laptop = await api.SignInAs("alice@test.local");

        Assert.Equal(HttpStatusCode.NoContent, (await phone.PostAsync("/api/auth/logout-all", null)).StatusCode);

        // The laptop still holds its cookie, but the session behind it is gone.
        Assert.Equal(HttpStatusCode.Unauthorized, (await laptop.GetAsync("/api/habits")).StatusCode);
    }

    [Fact]
    public async Task Deleting_the_session_row_signs_the_user_out_immediately()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");

        await using (var db = new Db(api))
            await db.Context.Sessions.ExecuteDeleteAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/habits")).StatusCode);
    }

    [Fact]
    public async Task Sessions_expire_after_14_days_without_activity()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");

        api.Time.Now = api.Time.Now.AddDays(15);

        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/habits")).StatusCode);
    }

    [Fact]
    public async Task Expired_sessions_are_cleaned_up()
    {
        using var api = new ApiFactory();
        await api.ClientFor("alice");

        await using var db = new Db(api);
        Assert.Equal(0, await SessionCleanupService.DeleteExpiredAsync(db.Context, api.Time.Now));
        Assert.Equal(1, await SessionCleanupService.DeleteExpiredAsync(db.Context, api.Time.Now.AddDays(15)));
    }

    [Fact]
    public async Task Changes_without_a_CSRF_token_are_rejected()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");
        c.DefaultRequestHeaders.Remove(AuthSetup.CsrfHeader);

        var res = await c.PostAsJsonAsync("/api/habits", new { name = "Gym" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        // Reading doesn't need the token.
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/habits")).StatusCode);
    }

    [Fact]
    public async Task The_token_from_before_sign_in_stops_working_after_it()
    {
        using var api = new ApiFactory();
        var c = await api.AnonymousClient();
        // AnonymousClient set an anonymous token; register without switching to the returned one.
        var res = await c.PostAsJsonAsync("/api/auth/register", new { email = "alice@test.local", password = ApiFactory.Password });
        res.EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/habits", new { name = "Gym" })).StatusCode);
    }

    [Fact]
    public async Task The_configured_admin_is_created_with_both_roles()
    {
        using var api = new ApiFactory(new()
        {
            ["Admin:Email"] = "owner@test.local",
            ["Admin:Password"] = "owner-pass1",
        });

        var c = await api.SignInAs("owner@test.local", "owner-pass1");
        var me = await c.GetFromJsonAsync<AuthUserDto>("/api/auth/me");

        Assert.Equal([Roles.Admin, Roles.User], me!.Roles.Order());
    }

    [Fact]
    public async Task Each_user_only_sees_their_own_data()
    {
        using var api = new ApiFactory();
        var alice = await api.ClientFor("alice");
        var bob = await api.ClientFor("bob");
        await alice.PostAsJsonAsync("/api/habits", new { id = "gym", name = "Gym" });

        Assert.Single((await alice.GetFromJsonAsync<List<HabitDto>>("/api/habits"))!);
        Assert.Empty((await bob.GetFromJsonAsync<List<HabitDto>>("/api/habits"))!);
    }
}
