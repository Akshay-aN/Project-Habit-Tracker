using System.Net;
using System.Text.Json;
using HabitTracker.Api.Models;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;

namespace HabitTracker.Api.Push;

public record PushNote(string Title, string Body);

public enum PushResult
{
    Sent,
    /// <summary>The browser's subscription has ended (permission removed, app uninstalled): forget the device.</summary>
    Gone,
    Failed,
}

/// <summary>Sends one notification to one device. Tests replace it.</summary>
public interface IPushSender
{
    Task<PushResult> SendAsync(PushDevice device, PushNote note, CancellationToken ct);
}

/// <summary>Web Push: encrypts the note for the device and hands it to the browser maker's push service.</summary>
public sealed class WebPushSender(HttpClient http, PushKeys keys, IConfiguration config, ILogger<WebPushSender> logger) : IPushSender
{
    public async Task<PushResult> SendAsync(PushDevice device, PushNote note, CancellationToken ct)
    {
        try
        {
            var key = await keys.GetAsync(ct);
            using var vapid = new VapidAuthentication(key.PublicKey, key.PrivateKey) { Subject = config["Push:Subject"] };
            // Never wait for a push service that asks to retry later; the next device shouldn't be held up.
            var client = new PushServiceClient(http) { AutoRetryAfter = false };

            var subscription = new PushSubscription { Endpoint = device.Endpoint };
            subscription.SetKey(PushEncryptionKeyName.P256DH, device.P256dh);
            subscription.SetKey(PushEncryptionKeyName.Auth, device.Auth);

            await client.RequestPushMessageDeliveryAsync(subscription, new PushMessage(JsonSerializer.Serialize(note, JsonSerializerOptions.Web))
            {
                // A phone that is off gets it later the same evening, or not at all.
                TimeToLive = (int)TimeSpan.FromHours(4).TotalSeconds,
                // A newer reminder replaces one still waiting to be delivered.
                Topic = "habit-reminder",
                Urgency = PushMessageUrgency.High,
            }, vapid, ct);
            return PushResult.Sent;
        }
        catch (PushServiceClientException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            return PushResult.Gone;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            // The endpoint is a secret, so log only which service it was.
            var status = (e as PushServiceClientException)?.StatusCode;
            logger.LogWarning(e, "Push to {Service} failed ({Status})", new Uri(device.Endpoint).Host, status);
            return PushResult.Failed;
        }
    }
}
