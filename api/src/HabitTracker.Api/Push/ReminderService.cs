using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Endpoints;
using HabitTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Push;

/// <summary>
/// Once a minute, sends the daily reminder to users whose reminder time has come in their own time zone
/// and who still have habits left today.
/// </summary>
public sealed class ReminderService(
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<ReminderService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var sent = await SendDueAsync(
                    scope.ServiceProvider.GetRequiredService<AppDb>(),
                    scope.ServiceProvider.GetRequiredService<IPushSender>(),
                    scope.ServiceProvider.GetRequiredService<UserClock>(),
                    stoppingToken);
                if (sent > 0)
                    logger.LogInformation("Sent reminders to {Count} devices", sent);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Sending reminders failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Sends every reminder due now. Returns how many devices got one.</summary>
    public static async Task<int> SendDueAsync(AppDb db, IPushSender sender, UserClock clock, CancellationToken ct = default)
    {
        var rows = await db.Settings.Where(s => db.PushDevices.Any(d => d.UserId == s.UserId)).ToListAsync(ct);
        var sent = 0;

        foreach (var row in rows)
        {
            var now = clock.LocalNow(row.TimeZone);
            if (!ReminderPlan.Read(row.DataJson).IsDue(now, row.LastReminderDate))
                continue;

            // Marked first: a crash half way may lose a reminder, but never repeats it every minute.
            var today = DateOnly.FromDateTime(now);
            row.LastReminderDate = today;
            await db.SaveChangesAsync(ct);

            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == row.UserId, ct);
            if (user is null || AdminEndpoints.IsDeactivated(user))
                continue;

            var left = await HabitsLeftAsync(db, row.UserId, today, ct);
            if (left > 0)
                sent += await SendToUserAsync(db, sender, row.UserId, Note(left), ct);
        }
        return sent;
    }

    /// <summary>Sends a note to all of a user's devices and forgets the ones that are gone. Returns how many got it.</summary>
    public static async Task<int> SendToUserAsync(AppDb db, IPushSender sender, string userId, PushNote note, CancellationToken ct = default)
    {
        var sent = 0;
        foreach (var device in await db.PushDevices.AsNoTracking().Where(d => d.UserId == userId).ToListAsync(ct))
        {
            var result = await sender.SendAsync(device, note, ct);
            if (result == PushResult.Sent)
                sent++;
            else if (result == PushResult.Gone)
                await db.PushDevices.Where(d => d.Id == device.Id).ExecuteDeleteAsync(ct);
        }
        return sent;
    }

    private static PushNote Note(int left) =>
        new("⏰ Habit reminder", $"{left} habit{(left == 1 ? "" : "s")} left today. Keep your streak alive! 🔥");

    private static async Task<int> HabitsLeftAsync(AppDb db, string userId, DateOnly today, CancellationToken ct)
    {
        var open = await db.Habits
            .Where(h => h.UserId == userId && h.ArchivedAt == null)
            .Where(h => !db.Checks.Any(c => c.UserId == userId && c.HabitId == h.Id && c.CheckDate == today))
            .Select(h => h.Days)
            .ToListAsync(ct);
        return open.Count(days => WeekSchedule.IsScheduled(days, today));
    }
}
