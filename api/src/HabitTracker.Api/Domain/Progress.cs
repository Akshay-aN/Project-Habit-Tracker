namespace HabitTracker.Api.Domain;

/// <summary>Consecutive ticked calendar days: the run up to today (or yesterday), and the longest ever.</summary>
public readonly record struct Streak(int Current, int Best);

/// <summary>An active habit, as the progress rules need it.</summary>
public sealed record ProgressHabit(string Id, byte Days);

/// <summary>
/// A badge and how far along it is. Ids match the web app's (<c>web/src/lib/stats.ts</c>), which also holds
/// the names, icons and descriptions. Group is "global", or the habit id for a habit's streak badges.
/// </summary>
public sealed record BadgeProgress(string Id, string Group, bool Earned, double Progress);

/// <summary>
/// Streak and badge rules, ported from the web app's <c>stats.ts</c>. Both versions are tested against
/// <c>testdata/progress-cases.json</c>, so they give the same answers.
/// Streaks count every calendar day, including days a habit isn't scheduled (decided in the project scope).
/// </summary>
public static class Progress
{
    /// <summary>Habit badges: best streak of 3, 7, 14, 21, 30, 60 and 100 days.</summary>
    public static readonly int[] StreakMilestones = [3, 7, 14, 21, 30, 60, 100];

    /// <summary>Total-tick badges, in order.</summary>
    public static readonly (string Id, int Target)[] TickMilestones =
        [("first-check", 1), ("checks-50", 50), ("checks-100", 100), ("checks-500", 500)];

    /// <summary>
    /// Current streak counts back from today; if today isn't ticked yet it counts from yesterday,
    /// so the streak doesn't break before the day is over. Best is the longest run ever.
    /// </summary>
    public static Streak StreakOf(IReadOnlySet<DateOnly> dates, DateOnly today)
    {
        if (dates.Count == 0) return new Streak(0, 0);

        var sorted = dates.Order().ToArray();
        int best = 1, run = 1;
        for (var i = 1; i < sorted.Length; i++)
        {
            run = sorted[i].DayNumber == sorted[i - 1].DayNumber + 1 ? run + 1 : 1;
            best = Math.Max(best, run);
        }

        var day = dates.Contains(today) ? today : today.AddDays(-1);
        var current = 0;
        while (dates.Contains(day))
        {
            current++;
            day = day.AddDays(-1);
        }
        return new Streak(current, best);
    }

    /// <summary>Days on which every active habit was ticked. Empty when there are no habits.</summary>
    public static HashSet<DateOnly> PerfectDays(IReadOnlyList<ProgressHabit> habits, IReadOnlyDictionary<string, HashSet<DateOnly>> byHabit)
    {
        if (habits.Count == 0) return [];
        var sets = habits.Select(h => DatesOf(byHabit, h.Id)).OrderBy(s => s.Count).ToList();
        return sets[0].Where(d => sets.All(s => s.Contains(d))).ToHashSet();
    }

    /// <summary>A habit's goal for a month: the number of its scheduled days in that month.</summary>
    public static int GoalFor(byte days, int year, int month)
    {
        var count = 0;
        for (var d = 1; d <= DateTime.DaysInMonth(year, month); d++)
            if (WeekSchedule.IsScheduled(days, new DateOnly(year, month, d)))
                count++;
        return count;
    }

    /// <summary>
    /// True if, in some month that has ticks, every active habit was done on all of its scheduled days.
    /// Ticks on unscheduled days don't count toward the goal.
    /// </summary>
    public static bool HasPerfectMonth(IReadOnlyList<ProgressHabit> habits, IReadOnlyDictionary<string, HashSet<DateOnly>> byHabit)
    {
        if (habits.Count == 0) return false;
        var months = byHabit.Values.SelectMany(s => s).Select(d => (d.Year, d.Month)).ToHashSet();
        return months.Any(m => habits.All(h =>
        {
            var done = DatesOf(byHabit, h.Id).Count(d => d.Year == m.Year && d.Month == m.Month && WeekSchedule.IsScheduled(h.Days, d));
            return done >= GoalFor(h.Days, m.Year, m.Month);
        }));
    }

    /// <summary>
    /// Every badge with its progress. Global badges first (total ticks, Perfect Day, Week, Month), then
    /// each habit's streak badges. totalTicks includes ticks of archived habits.
    /// </summary>
    public static List<BadgeProgress> Badges(
        IReadOnlyList<ProgressHabit> habits, IReadOnlyDictionary<string, HashSet<DateOnly>> byHabit, int totalTicks, DateOnly today)
    {
        var perfect = PerfectDays(habits, byHabit);
        var perfectStreak = StreakOf(perfect, today);
        var perfectMonth = HasPerfectMonth(habits, byHabit);

        static BadgeProgress Reached(string id, string group, int value, int target) =>
            new(id, group, value >= target, Math.Min((double)value / target, 1));

        var list = TickMilestones.Select(t => Reached(t.Id, "global", totalTicks, t.Target)).ToList();
        list.Add(Reached("perfect-day", "global", perfect.Count, 1));
        list.Add(Reached("perfect-week", "global", perfectStreak.Best, 7));
        list.Add(new BadgeProgress("perfect-month", "global", perfectMonth, perfectMonth ? 1 : 0));

        foreach (var h in habits)
        {
            var best = StreakOf(DatesOf(byHabit, h.Id), today).Best;
            list.AddRange(StreakMilestones.Select(days => Reached($"streak-{h.Id}-{days}", h.Id, best, days)));
        }
        return list;
    }

    /// <summary>Groups ticks by habit id (ids compare case-insensitively, like the rest of the API).</summary>
    public static Dictionary<string, HashSet<DateOnly>> ByHabit(IEnumerable<(string HabitId, DateOnly Date)> checks)
    {
        var map = new Dictionary<string, HashSet<DateOnly>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (habitId, date) in checks)
        {
            if (!map.TryGetValue(habitId, out var set)) map[habitId] = set = [];
            set.Add(date);
        }
        return map;
    }

    private static HashSet<DateOnly> DatesOf(IReadOnlyDictionary<string, HashSet<DateOnly>> byHabit, string id) =>
        byHabit.TryGetValue(id, out var set) ? set : [];
}
