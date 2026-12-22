namespace HabitTracker.Api.Domain;

/// <summary>An active habit, as the stats rules need it. Start is the first day it counts from.</summary>
public sealed record StatsHabit(string Id, byte Days, DateOnly Start);

/// <summary>Ticks on scheduled days, out of scheduled days. Completion is null when nothing was scheduled.</summary>
public readonly record struct Tally(int Done, int Scheduled)
{
    public double? Completion => Scheduled == 0 ? null : (double)Done / Scheduled;

    public static Tally operator +(Tally a, Tally b) => new(a.Done + b.Done, a.Scheduled + b.Scheduled);
}

/// <summary>
/// Completion rules for the Stats page and its trends:
/// <list type="bullet">
/// <item>Completion = ticks on scheduled days ÷ scheduled days. Ticks on unscheduled days don't count.</item>
/// <item>Only days up to today count, so the current week or month isn't marked down for days still to come.</item>
/// <item>A habit counts from its start: the day it was created, or its first tick if that is earlier
/// (habits restored from a backup have older ticks than their creation date).</item>
/// <item>Weeks run Monday to Sunday.</item>
/// </list>
/// </summary>
public static class Stats
{
    /// <summary>One habit's tally over [from, to], limited to its start and to today.</summary>
    public static Tally TallyOf(StatsHabit habit, IReadOnlySet<DateOnly> ticks, DateOnly from, DateOnly to, DateOnly today)
    {
        var first = from > habit.Start ? from : habit.Start;
        var last = to < today ? to : today;
        int done = 0, scheduled = 0;
        for (var d = first; d <= last; d = d.AddDays(1))
        {
            if (!WeekSchedule.IsScheduled(habit.Days, d)) continue;
            scheduled++;
            if (ticks.Contains(d)) done++;
        }
        return new Tally(done, scheduled);
    }

    /// <summary>All habits together over [from, to].</summary>
    public static Tally TallyAll(
        IReadOnlyList<StatsHabit> habits, IReadOnlyDictionary<string, HashSet<DateOnly>> byHabit, DateOnly from, DateOnly to, DateOnly today) =>
        habits.Aggregate(new Tally(), (sum, h) => sum + TallyOf(h, Ticks(byHabit, h.Id), from, to, today));

    /// <summary>The Monday on or before the date.</summary>
    public static DateOnly WeekStart(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    /// <summary>The last <paramref name="count"/> weeks (Monday to Sunday), oldest first, ending with this week.</summary>
    public static List<(DateOnly Start, DateOnly End)> LastWeeks(DateOnly today, int count)
    {
        var thisWeek = WeekStart(today);
        return Enumerable.Range(0, count)
            .Select(i => thisWeek.AddDays(-7 * (count - 1 - i)))
            .Select(start => (start, start.AddDays(6)))
            .ToList();
    }

    /// <summary>The last <paramref name="count"/> calendar months, oldest first, ending with this month.</summary>
    public static List<(DateOnly Start, DateOnly End)> LastMonths(DateOnly today, int count)
    {
        var thisMonth = new DateOnly(today.Year, today.Month, 1);
        return Enumerable.Range(0, count)
            .Select(i => thisMonth.AddMonths(-(count - 1 - i)))
            .Select(start => (start, start.AddMonths(1).AddDays(-1)))
            .ToList();
    }

    /// <summary>A habit's start: its creation day, or its first tick if that is earlier.</summary>
    public static DateOnly StartOf(DateOnly created, IReadOnlySet<DateOnly> ticks) =>
        ticks.Count > 0 && ticks.Min() is var firstTick && firstTick < created ? firstTick : created;

    public static IReadOnlySet<DateOnly> Ticks(IReadOnlyDictionary<string, HashSet<DateOnly>> byHabit, string id) =>
        byHabit.TryGetValue(id, out var set) ? set : new HashSet<DateOnly>();
}
