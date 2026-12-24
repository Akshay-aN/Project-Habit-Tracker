using System.Security.Cryptography;
using HabitTracker.Api.Data;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Push;

/// <summary>This server's VAPID key pair, made on first use and kept in the database.</summary>
public sealed class PushKeys(IServiceScopeFactory scopes, TimeProvider time)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private VapidKey? _key;

    public async Task<VapidKey> GetAsync(CancellationToken ct = default)
    {
        if (_key is not null)
            return _key;

        await _gate.WaitAsync(ct);
        try
        {
            if (_key is not null)
                return _key;
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDb>();
            var key = await db.VapidKeys.AsNoTracking().FirstOrDefaultAsync(ct);
            if (key is null)
            {
                key = Create(time.GetUtcNow());
                db.VapidKeys.Add(key);
                await db.SaveChangesAsync(ct);
            }
            return _key = key;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>A new P-256 key pair in the form browsers and push services expect.</summary>
    internal static VapidKey Create(DateTimeOffset now)
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = ec.ExportParameters(includePrivateParameters: true);
        return new VapidKey
        {
            // 0x04 marks an uncompressed point: X then Y.
            PublicKey = WebEncoders.Base64UrlEncode([0x04, .. p.Q.X!, .. p.Q.Y!]),
            PrivateKey = WebEncoders.Base64UrlEncode(p.D!),
            CreatedAt = now,
        };
    }
}
