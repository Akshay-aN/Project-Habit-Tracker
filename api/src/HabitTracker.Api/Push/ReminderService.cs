using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Endpoints;
using HabitTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Push;

/// <summary>
/// Once a minute, sends the reminders whose time has come in the user's own time zone, if there is still
/// something to tick: the daily one, and those of habits with their own time.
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
                    logger.LogInformation("Sent {Count} reminder notifications", sent);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Sending reminders failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Sends every reminder due now: the daily ones and those of single habits. Returns how many notifications went out.</summary>
    public static async Task<int> SendDueAsync(AppDb db, IPushSender sender, UserClock clock, CancellationToken ct = default)
    {
        var rows = await db.Settings.Where(s => db.PushDevices.Any(d => d.UserId == s.UserId)).ToListAsync(ct);
        var timed = (await db.Habits
            .Where(h => h.ReminderTime != null && h.ArchivedAt == null && db.PushDevices.Any(d => d.UserId == h.UserId))
            .OrderBy(h => h.Order)
            .ToListAsync(ct)).ToLookup(h => h.UserId);
        var sent = 0;

        foreach (var row in rows)
        {
            var now = clock.LocalNow(row.TimeZone);
            var today = DateOnly.FromDateTime(now);
            var plan = ReminderPlan.Read(row.DataJson);
            if (!plan.Enabled)
                continue;
            var daily = plan.IsDue(now, row.LastReminderDate);
            var due = timed[row.UserId].Where(h => new ReminderPlan(true, h.ReminderTime!.Value).IsDue(now, h.LastReminderDate)).ToList();
            if (!daily && due.Count == 0)
                continue;

            // Marked first: a crash half way may lose a reminder, but never repeats it every minute.
            if (daily)
                row.LastReminderDate = today;
            foreach (var habit in due)
                habit.LastReminderDate = today;
            await db.SaveChangesAsync(ct);

            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == row.UserId, ct);
            if (user is null || AdminEndpoints.IsDeactivated(user))
                continue;

            var open = await OpenHabitsAsync(db, row.UserId, today, ct);
            var missed = due.Where(h => open.Any(o => o.Id == h.Id)).ToList();
            if (missed.Count > 0)
                sent += await SendToUserAsync(db, sender, row.UserId, HabitNote(missed), ct);

            // Leaves out habits whose own reminder comes at the same time or later.
            var left = open.Count(h => h.ReminderTime is null || h.ReminderTime < plan.Time);
            if (daily && left > 0)
                sent += await SendToUserAsync(db, sender, row.UserId, DailyNote(left), ct);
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

    private static PushNote DailyNote(int left) =>
        new("⏰ Habit reminder", $"{left} habit{(left == 1 ? "" : "s")} left today. Keep your streak alive! 🔥");

    /// <summary>Habits due at the same moment share one notification.</summary>
    private static PushNote HabitNote(List<Habit> habits)
    {
        const string body = "Not ticked yet today. Keep your streak alive! 🔥";
        var tag = $"habit-{habits[0].Id}";
        if (habits.Count == 1)
            return new($"⏰ {habits[0].Name}", body, tag);
        var names = string.Join(", ", habits.Take(3).Select(h => h.Name)) + (habits.Count > 3 ? $" and {habits.Count - 3} more" : "");
        return new($"⏰ {habits.Count} habits to do", $"{names}. {body}", tag);
    }

    private sealed record OpenHabit(string Id, byte Days, TimeOnly? ReminderTime);

    /// <summary>Habits scheduled today that aren't ticked yet.</summary>
    private static async Task<List<OpenHabit>> OpenHabitsAsync(AppDb db, string userId, DateOnly today, CancellationToken ct)
    {
        var open = await db.Habits
            .Where(h => h.UserId == userId && h.ArchivedAt == null)
            .Where(h => !db.Checks.Any(c => c.UserId == userId && c.HabitId == h.Id && c.CheckDate == today))
            .Select(h => new OpenHabit(h.Id, h.Days, h.ReminderTime))
            .ToListAsync(ct);
        return open.Where(h => WeekSchedule.IsScheduled(h.Days, today)).ToList();
    }
}
