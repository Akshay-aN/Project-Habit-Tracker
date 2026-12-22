namespace HabitTracker.Api.Domain;

/// <summary>
/// A habit's weekdays, stored as a 7-bit mask. Bit n is <see cref="DayOfWeek"/> n,
/// so bit 0 is Sunday and bit 6 is Saturday (the same numbering as JavaScript's Date.getDay()).
/// The API exposes it as a list of day numbers, e.g. [1, 3, 5] for Mon/Wed/Fri.
/// </summary>
public static class WeekSchedule
{
    public const byte EveryDay = 0b111_1111;

    public static bool IsValidDay(int day) => day is >= 0 and <= 6;

    /// <summary>Builds a mask from day numbers (0 = Sunday … 6 = Saturday). Invalid numbers are ignored.</summary>
    public static byte FromDays(IEnumerable<int> days)
    {
        byte mask = 0;
        foreach (var d in days)
            if (IsValidDay(d))
                mask |= (byte)(1 << d);
        return mask;
    }

    public static int[] ToDays(byte mask) =>
        Enumerable.Range(0, 7).Where(d => (mask & (1 << d)) != 0).ToArray();

    public static bool IsScheduled(byte mask, DateOnly date) => (mask & (1 << (int)date.DayOfWeek)) != 0;
}
