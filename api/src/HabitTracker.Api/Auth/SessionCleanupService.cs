using HabitTracker.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Auth;

/// <summary>Deletes expired sessions once an hour.</summary>
public sealed class SessionCleanupService(
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<SessionCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    public static Task<int> DeleteExpiredAsync(AppDb db, DateTimeOffset now) =>
        db.Sessions.Where(s => s.ExpiresAt <= now).ExecuteDeleteAsync();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDb>();
                var deleted = await DeleteExpiredAsync(db, time.GetUtcNow());
                if (deleted > 0)
                    logger.LogInformation("Deleted {Count} expired sessions", deleted);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Session cleanup failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
