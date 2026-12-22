using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Endpoints;

/// <summary>
/// The admin's User Progress Dashboard: usage across all users, and each user's progress worked out with
/// the same rules as their own Stats and Badges pages (Domain/Stats.cs, Domain/Progress.cs), for each
/// user's own today. Everything is read in a few queries and computed in memory.
/// </summary>
public static class AdminDashboard
{
    public static async Task<AdminDashboardDto> BuildAsync(AppDb db, UserClock clock, TimeProvider time)
    {
        var now = time.GetUtcNow();
        var todayUtc = clock.Today(null);
        var since30 = todayUtc.AddDays(-29);
        var since7 = todayUtc.AddDays(-6);

        var users = await db.Users.AsNoTracking().OrderBy(u => u.Email).ToListAsync();
        var adminRoleId = await db.Roles.Where(r => r.Name == Roles.Admin).Select(r => r.Id).FirstOrDefaultAsync();
        var adminIds = (await db.UserRoles.Where(ur => ur.RoleId == adminRoleId).Select(ur => ur.UserId).ToListAsync()).ToHashSet();
        var timeZones = await db.Settings.ToDictionaryAsync(s => s.UserId, s => s.TimeZone);
        var habits = (await db.Habits.Where(h => h.ArchivedAt == null)
                .OrderBy(h => h.Order).ThenBy(h => h.Name)
                .Select(h => new { h.UserId, h.Id, h.Days, h.CreatedAt })
                .ToListAsync())
            .ToLookup(h => h.UserId);
        var checks = (await db.Checks.Select(c => new { c.UserId, c.HabitId, c.CheckDate }).ToListAsync())
            .ToLookup(c => c.UserId);

        var rows = new List<UserProgressRowDto>();
        foreach (var u in users)
        {
            var tz = timeZones.GetValueOrDefault(u.Id);
            var today = clock.Today(tz);
            var mine = checks[u.Id].ToList();
            var byHabit = Progress.ByHabit(mine.Select(c => (c.HabitId, c.CheckDate)));

            var statsHabits = habits[u.Id]
                .Select(h => new StatsHabit(h.Id, h.Days, Stats.StartOf(UserClock.DateOf(h.CreatedAt, tz), Stats.Ticks(byHabit, h.Id))))
                .ToList();
            var progressHabits = statsHabits.Select(h => new ProgressHabit(h.Id, h.Days)).ToList();

            var earliest = statsHabits.Count > 0 ? statsHabits.Min(h => h.Start) : today;
            var allTime = Stats.TallyAll(statsHabits, byHabit, earliest, today, today);
            var thisMonth = Stats.TallyAll(statsHabits, byHabit, new DateOnly(today.Year, today.Month, 1), today, today);
            var bestCurrent = progressHabits.Count == 0 ? 0 : progressHabits.Max(h => Progress.StreakOf(Stats.Ticks(byHabit, h.Id), today).Current);
            var perfectStreak = Progress.StreakOf(Progress.PerfectDays(progressHabits, byHabit), today).Current;
            var badges = Progress.Badges(progressHabits, byHabit, mine.Count, today);

            rows.Add(new UserProgressRowDto(
                u.Id, u.Email!, u.DisplayName, AdminEndpoints.IsDeactivated(u), statsHabits.Count,
                Dto(allTime), Dto(thisMonth), bestCurrent, perfectStreak,
                badges.Count(b => b.Earned), badges.Count,
                mine.Count(c => c.CheckDate >= today.AddDays(-29) && c.CheckDate <= today),
                mine.Count == 0 ? null : mine.Max(c => c.CheckDate).ToString("yyyy-MM-dd")));
        }

        var allChecks = checks.SelectMany(g => g).Where(c => c.CheckDate >= since30 && c.CheckDate <= todayUtc).ToList();
        var perDay = allChecks.GroupBy(c => c.CheckDate).ToDictionary(g => g.Key, g => (Ticks: g.Count(), Users: g.Select(c => c.UserId).Distinct().Count()));
        var last30 = Enumerable.Range(0, 30)
            .Select(i => since30.AddDays(i))
            .Select(d => perDay.TryGetValue(d, out var v)
                ? new DailyCountDto(d.ToString("yyyy-MM-dd"), v.Ticks, v.Users)
                : new DailyCountDto(d.ToString("yyyy-MM-dd"), 0, 0))
            .ToList();

        var usage = new UsageDto(
            Users: users.Count,
            Admins: users.Count(u => adminIds.Contains(u.Id)),
            Deactivated: users.Count(AdminEndpoints.IsDeactivated),
            NewUsersLast30Days: users.Count(u => u.CreatedAt >= now.AddDays(-30)),
            ActiveUsersLast7Days: allChecks.Where(c => c.CheckDate >= since7).Select(c => c.UserId).Distinct().Count(),
            Habits: habits.Sum(g => g.Count()),
            Ticks: checks.Sum(g => g.Count()),
            Last30Days: last30);

        return new AdminDashboardDto(todayUtc.ToString("yyyy-MM-dd"), usage, rows);
    }

    private static TallyDto Dto(Tally t) => new(t.Done, t.Scheduled, t.Completion);
}
