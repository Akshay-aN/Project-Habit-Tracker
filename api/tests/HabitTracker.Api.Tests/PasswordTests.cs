using System.Net;
using System.Net.Http.Json;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Email;
using HabitTracker.Api.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace HabitTracker.Api.Tests;

/// <summary>Forgotten passwords (a link by email) and changing the password while signed in.</summary>
public class PasswordTests
{
    private const string Email = "alice@test.local";
    private const string NewPassword = "brand-new-1";

    private sealed class Outbox : IMailSender
    {
        private readonly List<Mail> _mails = [];
        public bool Fail { get; set; }

        public Task SendAsync(Mail mail, CancellationToken ct)
        {
            lock (_mails) _mails.Add(mail);
            return Fail ? throw new InvalidOperationException("SMTP is down") : Task.CompletedTask;
        }

        public int Count { get { lock (_mails) return _mails.Count; } }

        /// <summary>Waits for the background mailer.</summary>
        public async Task<Mail> Mail(int number)
        {
            for (var i = 0; i < 200 && Count < number; i++) await Task.Delay(25);
            lock (_mails) return _mails[number - 1];
        }
    }

    private static ApiFactory NewApi(Outbox outbox) => new(new()
    {
        ["App:Url"] = "https://habits.example/",
        ["Email:Host"] = "smtp.example",
        ["Email:From"] = "Habit Tracker <habits@example.com>",
    }, services => services.AddSingleton<IMailSender>(outbox));

    private static async Task Forgot(ApiFactory api, string email) =>
        Assert.Equal(HttpStatusCode.NoContent, (await (await api.AnonymousClient()).PostAsJsonAsync("/api/auth/forgot-password", new { email })).StatusCode);

    /// <summary>What the web app reads from the link.</summary>
    private static (string User, string Token) Link(Mail mail)
    {
        var line = mail.Text.Split('\n').Single(l => l.StartsWith("https://")).Trim();
        const string start = "https://habits.example/#reset-password?";
        Assert.StartsWith(start, line);
        var q = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(line[start.Length..]);
        return (q["user"]!, q["token"]!);
    }

    private static async Task<HttpResponseMessage> Reset(ApiFactory api, (string User, string Token) link, string password = NewPassword) =>
        await (await api.AnonymousClient()).PostAsJsonAsync("/api/auth/reset-password", new { user = link.User, token = link.Token, password });

    private static async Task<HttpStatusCode> Login(ApiFactory api, string password) =>
        (await (await api.AnonymousClient()).PostAsJsonAsync("/api/auth/login", new { email = Email, password })).StatusCode;

    [Fact]
    public async Task The_emailed_link_sets_a_new_password_once_and_signs_out_every_device()
    {
        var outbox = new Outbox();
        using var api = NewApi(outbox);
        var phone = await api.ClientFor("alice");
        await Forgot(api, "ALICE@test.local");
        var mail = await outbox.Mail(1);
        Assert.Equal(Email, mail.To);
        var link = Link(mail);

        Assert.Equal(HttpStatusCode.BadRequest, (await Reset(api, link, "short")).StatusCode); // the link survives a weak try
        Assert.Equal(HttpStatusCode.NoContent, (await Reset(api, link)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await Login(api, ApiFactory.Password));
        Assert.Equal(HttpStatusCode.OK, await Login(api, NewPassword));

        var again = await Reset(api, link, "another-one-2");
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Contains("already used", await again.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_reset_also_unlocks_an_account_locked_by_wrong_passwords()
    {
        var outbox = new Outbox();
        using var api = NewApi(outbox);
        await api.ClientFor("alice");
        for (var i = 0; i < 5; i++) await Login(api, "wrong-pass1");
        Assert.Equal(HttpStatusCode.Forbidden, await Login(api, ApiFactory.Password));

        await Forgot(api, Email);
        await Reset(api, Link(await outbox.Mail(1)));
        Assert.Equal(HttpStatusCode.OK, await Login(api, NewPassword));
    }

    [Fact]
    public async Task Unknown_addresses_get_the_same_answer_and_no_email_and_repeats_are_held_back()
    {
        var outbox = new Outbox();
        using var api = NewApi(outbox);
        await api.ClientFor("alice");

        await Forgot(api, "nobody@test.local");
        await Forgot(api, Email);
        await Forgot(api, Email);
        await outbox.Mail(1);
        api.Time.Now += PasswordResetMailer.Cooldown;
        await Forgot(api, Email);

        await outbox.Mail(2);
        await Task.Delay(200);
        Assert.Equal(2, outbox.Count);
    }

    [Fact]
    public async Task A_failed_email_can_be_asked_for_again_at_once()
    {
        var outbox = new Outbox { Fail = true };
        using var api = NewApi(outbox);
        await api.ClientFor("alice");
        await Forgot(api, Email);
        await outbox.Mail(1);
        outbox.Fail = false;
        await Task.Delay(100);
        await Forgot(api, Email);
        Assert.Equal(HttpStatusCode.NoContent, (await Reset(api, Link(await outbox.Mail(2)))).StatusCode);
    }

    [Fact]
    public async Task Another_users_link_or_a_made_up_one_does_not_work()
    {
        var outbox = new Outbox();
        using var api = NewApi(outbox);
        await api.ClientFor("alice");
        var bob = (await (await api.ClientFor("bob")).GetFromJsonAsync<AuthUserDto>("/api/auth/me"))!;
        await Forgot(api, Email);
        var link = Link(await outbox.Mail(1));

        Assert.Equal(HttpStatusCode.BadRequest, (await Reset(api, (bob.Id, link.Token))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Reset(api, (link.User, "made-up"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Reset(api, ("no-such-user", link.Token))).StatusCode);
    }

    [Fact]
    public async Task Without_email_settings_people_are_sent_to_the_admin()
    {
        using var api = new ApiFactory();
        var res = await (await api.AnonymousClient()).PostAsJsonAsync("/api/auth/forgot-password", new { email = Email });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, res.StatusCode);
        Assert.Contains("Ask the admin", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Changing_the_password_keeps_this_device_signed_in_and_signs_out_the_others()
    {
        using var api = new ApiFactory();
        var here = await api.ClientFor("alice");
        var other = await api.SignInAs(Email);

        var res = await here.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = ApiFactory.Password, newPassword = NewPassword });

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await here.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await here.PutAsJsonAsync("/api/settings", new { theme = "dark" })).StatusCode); // same CSRF token
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await Login(api, NewPassword));
        Assert.Equal(HttpStatusCode.Unauthorized, await Login(api, ApiFactory.Password));
    }

    [Fact]
    public async Task Changing_the_password_needs_the_current_one_and_guessing_locks_it()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("alice");
        async Task<HttpStatusCode> Change(string current, string next) =>
            (await c.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = current, newPassword = next })).StatusCode;

        Assert.Equal(HttpStatusCode.BadRequest, await Change(ApiFactory.Password, "short"));
        for (var i = 0; i < 4; i++)
            Assert.Equal(HttpStatusCode.BadRequest, await Change("wrong-pass1", NewPassword));
        Assert.Equal(HttpStatusCode.Forbidden, await Change("wrong-pass1", NewPassword));
        Assert.Equal(HttpStatusCode.Forbidden, await Change(ApiFactory.Password, NewPassword));
    }
}
