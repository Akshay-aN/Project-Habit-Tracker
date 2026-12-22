namespace HabitTracker.Api.Models;

/// <summary>
/// A signed-in session. The browser's cookie holds only an encrypted session key; the
/// sign-in itself lives here, so the server can end a session at any time by deleting the row.
/// </summary>
public class Session
{
    /// <summary>SHA-256 hash (hex) of the session key. The key itself is never stored.</summary>
    public string Id { get; set; } = "";
    public string UserId { get; set; } = "";
    /// <summary>The serialized sign-in (user id, roles, expiry …).</summary>
    public byte[] Ticket { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
