using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using HabitTracker.Api.Data;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Models;
using HabitTracker.Api.Push;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Endpoints;

/// <summary>Which devices get a user's reminders (Web Push).</summary>
public static class PushEndpoints
{
    public const int MaxDevices = 20;
    private const int EndpointMax = 2048;

    // The server sends requests to these addresses, so accept only the browser makers' push services:
    // Chrome/Edge/Android, Firefox, Safari and Windows. A leading dot means any subdomain.
    private static readonly string[] PushHosts =
        ["fcm.googleapis.com", "jmt17.google.com", ".push.services.mozilla.com", ".push.apple.com", ".notify.windows.com"];

    public static RouteGroupBuilder MapPushEndpoints(this RouteGroupBuilder g)
    {
        // The browser needs this server's public key to subscribe.
        g.MapGet("/push/key", async (PushKeys keys, CancellationToken ct) =>
            Results.Ok(new PushKeyDto((await keys.GetAsync(ct)).PublicKey)));

        // Adds this device, or moves it to the current user when someone else used the browser before.
        g.MapPut("/push/devices", async (
            ClaimsPrincipal user, [FromBody] PushDeviceRequest? req, AppDb db, TimeProvider time) =>
        {
            var errors = Validate(req);
            if (errors.Any)
                return Validation.Problem("Push subscription is invalid.", errors);

            var userId = user.UserId();
            var id = IdOf(req!.Endpoint!);
            var device = await db.PushDevices.FindAsync(id);
            if (device?.UserId != userId && await db.PushDevices.CountAsync(d => d.UserId == userId) >= MaxDevices)
                return Validation.Problem($"At most {MaxDevices} devices can get reminders.");
            if (device is null)
                db.PushDevices.Add(device = new PushDevice { Id = id, CreatedAt = time.GetUtcNow() });

            device.UserId = userId;
            device.Endpoint = req.Endpoint!;
            device.P256dh = req.Keys!.P256dh!;
            device.Auth = req.Keys.Auth!;
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        g.MapDelete("/push/devices", async (
            ClaimsPrincipal user, [FromBody] RemovePushDeviceRequest? req, AppDb db) =>
        {
            if (string.IsNullOrWhiteSpace(req?.Endpoint))
                return Validation.Problem("endpoint is required.");
            var userId = user.UserId();
            var id = IdOf(req.Endpoint);
            await db.PushDevices.Where(d => d.Id == id && d.UserId == userId).ExecuteDeleteAsync();
            return Results.NoContent();
        });

        // Shows what a reminder looks like, on every device of the user.
        g.MapPost("/push/test", async (ClaimsPrincipal user, AppDb db, IPushSender sender, CancellationToken ct) =>
            Results.Ok(new PushTestDto(await ReminderService.SendToUserAsync(db, sender, user.UserId(),
                new PushNote("⏰ Habit reminder", "This is how your daily reminder will look."), ct))));

        return g;
    }

    internal static string IdOf(string endpoint) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)));

    private static Validation.Errors Validate(PushDeviceRequest? req)
    {
        var errors = new Validation.Errors();
        if (!IsPushService(req?.Endpoint))
            errors.Add("endpoint", "endpoint must be the https address of a known browser push service.");
        // An uncompressed P-256 point and a 16-byte secret.
        if (Decode(req?.Keys?.P256dh) is not { Length: 65 } point || point[0] != 0x04)
            errors.Add("keys.p256dh", "keys.p256dh must be a P-256 public key (base64url).");
        if (Decode(req?.Keys?.Auth) is not { Length: 16 })
            errors.Add("keys.auth", "keys.auth must be a 16-byte secret (base64url).");
        return errors;
    }

    internal static bool IsPushService(string? endpoint) =>
        endpoint is { Length: <= EndpointMax }
        && Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort
        && uri.UserInfo.Length == 0
        && PushHosts.Any(h => h[0] == '.'
            ? uri.Host.EndsWith(h, StringComparison.OrdinalIgnoreCase)
            : uri.Host.Equals(h, StringComparison.OrdinalIgnoreCase));

    private static byte[]? Decode(string? value)
    {
        if (value is not { Length: > 0 and <= 128 })
            return null;
        try { return WebEncoders.Base64UrlDecode(value); }
        catch (FormatException) { return null; }
    }
}
