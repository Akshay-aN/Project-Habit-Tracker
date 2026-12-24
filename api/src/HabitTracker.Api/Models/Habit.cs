using HabitTracker.Api.Domain;

namespace HabitTracker.Api.Models;

public class Habit
{
    public string Id { get; set; } = "";
    /// <summary>Owner's user id (the Identity user id, AspNetUsers.Id). Scopes rows to one user.</summary>
    public string UserId { get; set; } = "";
    /// <summary>Icon name from the frontend's Icon.tsx (older data may hold an emoji).</summary>
    public string Emoji { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Weekdays the habit is scheduled on, as a <see cref="WeekSchedule"/> bit mask.</summary>
    public byte Days { get; set; } = WeekSchedule.EveryDay;
    public int Order { get; set; }
    /// <summary>When to remind the user of this habit, in their own time. Null: only the daily reminder mentions it.</summary>
    public TimeOnly? ReminderTime { get; set; }
    /// <summary>The last date (the user's own) whose <see cref="ReminderTime"/> is dealt with: sent, or not needed.</summary>
    public DateOnly? LastReminderDate { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    /// <summary>Set when the user deletes the habit. Archived habits keep their ticks but are hidden and can't be ticked.</summary>
    public DateTimeOffset? ArchivedAt { get; set; }
}
