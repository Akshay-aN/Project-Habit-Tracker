using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Models;
using HabitTracker.Api.Push;
using HabitTracker.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace HabitTracker.Api.Tests;

/// <summary>Push devices and the daily reminder job. The clock starts at Tuesday 2026-12-22 10:00 UTC (15:30 in India).</summary>
public class ReminderTests
{
    private const string Phone = "https://fcm.googleapis.com/fcm/send/phone";
    private const string Laptop = "https://updates.push.services.mozilla.com/wpush/v2/laptop";

    /// <summary>Records what would be sent.</summary>
    private sealed class FakeSender : IPushSender
    {
        public List<(string Endpoint, PushNote Note)> Sent { get; } = [];
        public PushResult Result { get; set; } = PushResult.Sent;

        public Task<PushResult> SendAsync(PushDevice device, PushNote note, CancellationToken ct)
        {
            Sent.Add((device.Endpoint, note));
            return Task.FromResult(Result);
        }
    }

    private static object Device(string endpoint) => new
    {
        endpoint,
        keys = new { p256dh = PushKeys.Create(default).PublicKey, auth = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16)) },
    };

    private static async Task<HttpClient> UserInIndia(ApiFactory api, string name, string reminderTime = "15:30")
    {
        var c = await api.ClientFor(name);
        (await c.PutAsJsonAsync("/api/settings/time-zone", new { timeZone = "Asia/Kolkata" })).EnsureSuccessStatusCode();
        await SetReminder(c, reminderTime);
        await c.PostAsJsonAsync("/api/habits", new { id = "read", name = "Read" });
        await c.PostAsJsonAsync("/api/habits", new { id = "sunday", name = "Rest", days = new[] { 0 } }); // not today
        (await c.PutAsJsonAsync("/api/push/devices", Device(Phone + name))).EnsureSuccessStatusCode();
        return c;
    }

    private static async Task SetReminder(HttpClient c, string time, bool on = true) =>
        (await c.PutAsJsonAsync("/api/settings", new { notifyEnabled = on, reminderTime = time })).EnsureSuccessStatusCode();

    private static async Task<FakeSender> Run(ApiFactory api, FakeSender? sender = null)
    {
        sender ??= new FakeSender();
        await using var scope = api.Services.CreateAsyncScope();
        await ReminderService.SendDueAsync(scope.ServiceProvider.GetRequiredService<AppDb>(), sender, scope.ServiceProvider.GetRequiredService<UserClock>());
        return sender;
    }

    private static async Task<int> DeviceCount(ApiFactory api)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDb>().PushDevices.CountAsync();
    }

    [Fact]
    public async Task The_reminder_goes_out_once_a_day_at_the_users_own_time()
    {
        using var api = new ApiFactory();
        await UserInIndia(api, "asha", "16:00");

        Assert.Empty((await Run(api)).Sent); // 15:30 in India

        api.Time.Now = api.Time.Now.AddMinutes(30);
        var (_, note) = Assert.Single((await Run(api)).Sent);
        Assert.Contains("1 habit left today", note.Body);

        api.Time.Now = api.Time.Now.AddMinutes(1);
        Assert.Empty((await Run(api)).Sent);

        api.Time.Now = api.Time.Now.AddDays(1);
        Assert.Single((await Run(api)).Sent);
    }

    /// <summary>
    /// Chrome in India reports the old name, which the live server's Linux doesn't know. Checked by the saved
    /// name, because Windows knows both.
    /// </summary>
    [Theory]
    [InlineData("Asia/Calcutta", "Asia/Kolkata")]
    [InlineData("Europe/Kiev", "Europe/Kyiv")]
    [InlineData("Europe/London", "Europe/London")]
    public async Task A_renamed_time_zone_is_saved_by_its_current_name(string sent, string saved)
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("asha");
        (await c.PutAsJsonAsync("/api/settings/time-zone", new { timeZone = sent })).EnsureSuccessStatusCode();
        Assert.Equal(saved, (await c.GetFromJsonAsync<StoredDataDto>("/api/data"))!.TimeZone);
    }

    [Fact]
    public async Task Moving_to_another_time_zone_plans_todays_reminder_again()
    {
        using var api = new ApiFactory();
        var c = await UserInIndia(api, "asha"); // 15:30 there
        Assert.Single((await Run(api)).Sent);

        await c.PutAsJsonAsync("/api/settings/time-zone", new { timeZone = "Europe/London" }); // 10:00 there
        Assert.Empty((await Run(api)).Sent);
        api.Time.Now = api.Time.Now.AddHours(5.5);
        Assert.Single((await Run(api)).Sent);
    }

    [Fact]
    public async Task A_sleeping_server_sends_late_but_not_hours_late()
    {
        using var api = new ApiFactory();
        await UserInIndia(api, "asha");
        var start = api.Time.Now;

        api.Time.Now = start.Add(ReminderPlan.LatestDelay).AddMinutes(1);
        Assert.Empty((await Run(api)).Sent);
        api.Time.Now = start.Add(ReminderPlan.LatestDelay);
        Assert.Single((await Run(api)).Sent);
    }

    [Fact]
    public async Task No_reminder_when_everything_is_done_or_reminders_are_off()
    {
        using var api = new ApiFactory();
        var done = await UserInIndia(api, "done");
        (await done.TickAsync("read", "2026-12-22")).EnsureSuccessStatusCode();
        var off = await UserInIndia(api, "off");
        await SetReminder(off, "15:30", on: false);

        Assert.Empty((await Run(api)).Sent);
    }

    [Fact]
    public async Task A_new_time_later_today_reminds_again_and_a_past_time_waits_for_tomorrow()
    {
        using var api = new ApiFactory();
        var c = await UserInIndia(api, "asha");
        Assert.Single((await Run(api)).Sent);

        await SetReminder(c, "15:00");
        Assert.Empty((await Run(api)).Sent);

        await SetReminder(c, "15:45");
        api.Time.Now = api.Time.Now.AddMinutes(15);
        Assert.Single((await Run(api)).Sent);
    }

    [Fact]
    public async Task Other_settings_changes_do_not_repeat_a_reminder()
    {
        using var api = new ApiFactory();
        var c = await UserInIndia(api, "asha");
        Assert.Single((await Run(api)).Sent);
        await c.PutAsJsonAsync("/api/settings", new { notifyEnabled = true, reminderTime = "15:30", theme = "dark" });
        Assert.Empty((await Run(api)).Sent);
    }

    [Fact]
    public async Task Every_device_is_reminded_and_devices_that_are_gone_are_forgotten()
    {
        using var api = new ApiFactory();
        var c = await UserInIndia(api, "asha");
        await c.PutAsJsonAsync("/api/push/devices", Device(Laptop));
        await c.PutAsJsonAsync("/api/push/devices", Device(Laptop)); // again: still one device

        Assert.Equal(2, (await Run(api, new FakeSender { Result = PushResult.Gone })).Sent.Count);
        Assert.Equal(0, await DeviceCount(api));
    }

    [Fact]
    public async Task A_shared_browser_belongs_to_whoever_signed_in_last()
    {
        using var api = new ApiFactory();
        await UserInIndia(api, "asha");
        var ben = await UserInIndia(api, "ben");
        await ben.PutAsJsonAsync("/api/push/devices", Device(Phone + "asha"));

        // Both of Ben's devices, and nothing for Asha.
        Assert.Equal(2, (await Run(api)).Sent.Count);
        await using var scope = api.Services.CreateAsyncScope();
        Assert.Single(await scope.ServiceProvider.GetRequiredService<AppDb>().PushDevices.Select(d => d.UserId).Distinct().ToListAsync());
    }

    [Fact]
    public async Task Removing_a_device_works_only_for_its_owner_and_signing_out_everywhere_removes_all()
    {
        using var api = new ApiFactory();
        var asha = await UserInIndia(api, "asha");
        var ben = await UserInIndia(api, "ben");

        async Task Remove(HttpClient c) => (await c.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/push/devices")
        {
            Content = JsonContent.Create(new { endpoint = Phone + "asha" }),
        })).EnsureSuccessStatusCode();

        await Remove(ben);
        Assert.Equal(2, await DeviceCount(api));
        await Remove(asha);
        Assert.Equal(1, await DeviceCount(api));
        (await ben.PostAsync("/api/auth/logout-all", null)).EnsureSuccessStatusCode();
        Assert.Equal(0, await DeviceCount(api));
    }

    [Theory]
    [InlineData("http://fcm.googleapis.com/fcm/send/x")]
    [InlineData("https://localhost/x")]
    [InlineData("https://169.254.169.254/metadata")]
    [InlineData("https://evilfcm.googleapis.com.example.com/x")]
    [InlineData("https://notpush.apple.com/x")]
    [InlineData("https://fcm.googleapis.com:8443/x")]
    [InlineData("https://fcm.googleapis.com@example.com/x")]
    public async Task Only_browser_push_services_are_accepted(string endpoint)
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("mallory");
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/api/push/devices", Device(endpoint))).StatusCode);
    }

    [Fact]
    public async Task Broken_keys_are_rejected_and_push_needs_sign_in()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("asha");
        var res = await c.PutAsJsonAsync("/api/push/devices", new { endpoint = Phone, keys = new { p256dh = "abc", auth = "***" } });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await (await api.AnonymousClient()).GetAsync("/api/push/key")).StatusCode);
    }

    [Fact]
    public async Task The_server_key_is_made_once_and_kept()
    {
        using var api = new ApiFactory();
        var c = await api.ClientFor("asha");
        var first = (await c.GetFromJsonAsync<PushKeyDto>("/api/push/key"))!.PublicKey;
        Assert.Equal(65, WebEncoders.Base64UrlDecode(first).Length);

        // A fresh store (as after a restart) reads the same key from the database.
        var restarted = new PushKeys(api.Services.GetRequiredService<IServiceScopeFactory>(), api.Time);
        Assert.Equal(first, (await restarted.GetAsync()).PublicKey);
    }

    private static async Task SetHabitTime(HttpClient c, string id, string time) =>
        (await c.PutAsJsonAsync($"/api/habits/{id}", new { reminderTime = time })).EnsureSuccessStatusCode();

    [Fact]
    public async Task A_habit_with_its_own_time_is_reminded_by_name_once_a_day_if_it_is_not_ticked()
    {
        using var api = new ApiFactory();
        var c = await UserInIndia(api, "asha", "23:00");
        await SetHabitTime(c, "read", "16:00");
        await SetHabitTime(c, "sunday", "16:00"); // not scheduled today
        Assert.Empty((await Run(api)).Sent); // 15:30

        api.Time.Now = api.Time.Now.AddMinutes(30);
        var note = Assert.Single((await Run(api)).Sent).Note;
        Assert.Contains("Read", note.Title);
        Assert.Equal("habit-read", note.Tag);
        api.Time.Now = api.Time.Now.AddMinutes(1);
        Assert.Empty((await Run(api)).Sent);

        api.Time.Now = api.Time.Now.AddDays(1);
        (await c.TickAsync("read", "2026-12-23")).EnsureSuccessStatusCode();
        Assert.Empty((await Run(api)).Sent);
        api.Time.Now = api.Time.Now.AddDays(1);
        Assert.Single((await Run(api)).Sent);
    }

    [Fact]
    public async Task Habits_have_different_times_and_those_at_the_same_time_share_a_notification()
    {
        using var api = new ApiFactory();
        var c = await UserInIndia(api, "asha", "23:00");
        await SetHabitTime(c, "read", "16:00");
        foreach (var (id, time) in new[] { ("walk", "16:00"), ("water", "17:00") })
            (await c.PostAsJsonAsync("/api/habits", new { id, name = id, reminderTime = time })).EnsureSuccessStatusCode();

        api.Time.Now = api.Time.Now.AddMinutes(30);
        Assert.Contains("Read, walk.", Assert.Single((await Run(api)).Sent).Note.Body);
        api.Time.Now = api.Time.Now.AddHours(1);
        Assert.Contains("water", Assert.Single((await Run(api)).Sent).Note.Title);
    }

    [Theory]
    [InlineData("15:35", 1)] // missed: the daily reminder at 16:00 counts it again
    [InlineData("16:00", 0)] // reminded by itself at that moment
    [InlineData("22:00", 0)] // its own reminder is still to come
    public async Task The_daily_reminder_leaves_out_habits_whose_own_time_is_not_over(string habitTime, int daily)
    {
        using var api = new ApiFactory();
        var c = await UserInIndia(api, "asha", "16:00");
        await SetHabitTime(c, "read", habitTime);
        api.Time.Now = api.Time.Now.AddMinutes(5);
        await Run(api);
        api.Time.Now = api.Time.Now.AddMinutes(25);
        Assert.Equal(daily, (await Run(api)).Sent.Count(s => s.Note.Tag == PushNote.Daily));
    }

    [Fact]
    public async Task A_habit_time_already_past_starts_tomorrow_and_an_empty_one_removes_it()
    {
        using var api = new ApiFactory();
        var c = await UserInIndia(api, "asha", "23:00");
        await SetHabitTime(c, "read", "15:00");
        Assert.Empty((await Run(api)).Sent);
        await c.PutAsJsonAsync("/api/habits/read", new { name = "Read more" }); // keeps the time
        Assert.Equal("15:00", (await c.GetFromJsonAsync<List<HabitDto>>("/api/habits"))!.Single(h => h.Id == "read").ReminderTime);

        api.Time.Now = api.Time.Now.AddDays(1);
        Assert.Single((await Run(api)).Sent);
        await SetHabitTime(c, "read", "");
        api.Time.Now = api.Time.Now.AddDays(1);
        Assert.Empty((await Run(api)).Sent);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/api/habits/read", new { reminderTime = "25:00" })).StatusCode);
    }

    [Fact]
    public async Task Habit_times_stop_with_notifications_off_and_do_not_fire_at_once_when_turned_on()
    {
        using var api = new ApiFactory();
        var c = await UserInIndia(api, "asha", "23:00");
        await SetHabitTime(c, "read", "16:00");
        await SetReminder(c, "23:00", on: false);
        api.Time.Now = api.Time.Now.AddHours(1);
        Assert.Empty((await Run(api)).Sent);
        await SetReminder(c, "23:00");
        Assert.Empty((await Run(api)).Sent);
    }

    [Fact]
    public async Task A_backup_brings_habit_times_back()
    {
        using var api = new ApiFactory();
        var c = await UserInIndia(api, "asha", "23:00");
        (await c.PutAsJsonAsync("/api/data", new
        {
            habits = new[] { new { id = "a", name = "A", order = 0, reminderTime = (string?)"16:00" }, new { id = "b", name = "B", order = 1, reminderTime = (string?)null } },
            checks = Array.Empty<string>(),
            settings = new { notifyEnabled = true, reminderTime = "23:00" },
        })).EnsureSuccessStatusCode();
        Assert.Equal(["16:00", null], (await c.GetFromJsonAsync<StoredDataDto>("/api/data"))!.Habits.Select(h => h.ReminderTime));
        api.Time.Now = api.Time.Now.AddMinutes(30);
        Assert.Equal("⏰ A", Assert.Single((await Run(api)).Sent).Note.Title);
    }

    private sealed class PushServiceStub(HttpStatusCode answer) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public byte[] Body { get; private set; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            Body = await request.Content!.ReadAsByteArrayAsync(ct);
            return new HttpResponseMessage(answer) { Content = new StringContent("") };
        }
    }

    [Theory]
    [InlineData(HttpStatusCode.Created, PushResult.Sent)]
    [InlineData(HttpStatusCode.Gone, PushResult.Gone)]
    [InlineData(HttpStatusCode.NotFound, PushResult.Gone)]
    [InlineData(HttpStatusCode.TooManyRequests, PushResult.Failed)]
    public async Task Messages_are_signed_and_encrypted_for_the_device(HttpStatusCode answer, PushResult expected)
    {
        using var api = new ApiFactory();
        var stub = new PushServiceStub(answer);
        var config = new ConfigurationBuilder().AddInMemoryCollection([new("Push:Subject", "https://habits.example")]).Build();
        var sender = new WebPushSender(new HttpClient(stub), api.Services.GetRequiredService<PushKeys>(), config, NullLogger<WebPushSender>.Instance);
        using var browser = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var q = browser.ExportParameters(false).Q;
        var auth = RandomNumberGenerator.GetBytes(16);
        byte[] browserPublic = [0x04, .. q.X!, .. q.Y!];

        var result = await sender.SendAsync(new PushDevice
        {
            Endpoint = Phone,
            P256dh = WebEncoders.Base64UrlEncode(browserPublic),
            Auth = WebEncoders.Base64UrlEncode(auth),
        }, new PushNote("Title", "3 habits left"), default);

        Assert.Equal(expected, result);
        Assert.Equal("vapid", stub.Request!.Headers.Authorization?.Scheme);
        Assert.Matches("^[A-Za-z0-9_-]{32}$", Assert.Single(stub.Request.Headers.GetValues("Topic")));
        Assert.Contains("\"body\":\"3 habits left\"", Decrypt(stub.Body, browser, browserPublic, auth));
    }

    /// <summary>What a browser does with a message (RFC 8291 and RFC 8188, one record).</summary>
    private static string Decrypt(byte[] body, ECDiffieHellman browser, byte[] browserPublic, byte[] auth)
    {
        var salt = body[..16];
        var serverPublic = body[21..(21 + body[20])];
        var cipher = body[(21 + body[20])..];
        using var server = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = serverPublic[1..33], Y = serverPublic[33..65] },
        });
        var shared = browser.DeriveRawSecretAgreement(server.PublicKey);
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, auth, [.. "WebPush: info\0"u8, .. browserPublic, .. serverPublic]);
        var key = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, salt, "Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, salt, "Content-Encoding: nonce\0"u8.ToArray());
        var plain = new byte[cipher.Length - 16];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(nonce, cipher[..^16], cipher[^16..], plain);
        return System.Text.Encoding.UTF8.GetString(plain).TrimEnd('\0', '\x02');
    }
}
