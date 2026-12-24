using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using HabitTracker.Api.Data;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Auth;

/// <summary>
/// Keeps sign-in sessions in the Sessions table instead of inside the cookie.
/// The cookie handler calls this on sign-in, on each request, on sliding renewal and on sign-out.
/// Only a hash of the session key is stored, so a copy of the database can't be used to sign in.
/// </summary>
public sealed class DbTicketStore(IServiceScopeFactory scopes, TimeProvider time) : ITicketStore
{
    /// <summary>How long a session lasts without activity. Each request in the second half renews it.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(14);

    /// <summary>The key in the sign-in's properties that holds its own row id in Sessions.</summary>
    public const string SessionIdItem = "session_id";

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var now = time.GetUtcNow();

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        db.Sessions.Add(new Session
        {
            Id = Hash(key),
            UserId = ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? throw new InvalidOperationException("Sign-in has no user id."),
            Ticket = TicketSerializer.Default.Serialize(ticket),
            CreatedAt = now,
            ExpiresAt = ticket.Properties.ExpiresUtc ?? now + Lifetime,
        });
        await db.SaveChangesAsync();
        return key;
    }

    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var session = await db.Sessions.FindAsync(Hash(key));
        if (session is null)
            return; // Ended meanwhile (signed out elsewhere); don't bring it back.

        session.Ticket = TicketSerializer.Default.Serialize(ticket);
        session.ExpiresAt = ticket.Properties.ExpiresUtc ?? time.GetUtcNow() + Lifetime;
        await db.SaveChangesAsync();
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var session = await db.Sessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == Hash(key));
        if (session is null || session.ExpiresAt <= time.GetUtcNow())
            return null;
        var ticket = TicketSerializer.Default.Deserialize(session.Ticket);
        if (ticket is not null)
            ticket.Properties.Items[SessionIdItem] = session.Id;
        return ticket;
    }

    public async Task RemoveAsync(string key)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var id = Hash(key);
        await db.Sessions.Where(s => s.Id == id).ExecuteDeleteAsync();
    }

    private static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}
