namespace HabitTracker.Api.Models;

/// <summary>One browser on one device that agreed to receive a user's reminders (a Web Push subscription).</summary>
public class PushDevice
{
    /// <summary>SHA-256 hash (hex) of the endpoint, which itself is too long for a key.</summary>
    public string Id { get; set; } = "";
    public string UserId { get; set; } = "";
    /// <summary>The push service address for this browser. Anyone holding it and the keys could message the device.</summary>
    public string Endpoint { get; set; } = "";
    /// <summary>The browser's public key, used to encrypt each message (base64url).</summary>
    public string P256dh { get; set; } = "";
    /// <summary>The browser's auth secret, used to encrypt each message (base64url).</summary>
    public string Auth { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// The key pair that identifies this server to push services (VAPID). Made once, on first use.
/// Browsers tie their subscription to the public key, so it must not change.
/// </summary>
public class VapidKey
{
    public const int OnlyId = 1;

    public int Id { get; set; } = OnlyId;
    public string PublicKey { get; set; } = "";
    public string PrivateKey { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
