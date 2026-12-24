namespace HabitTracker.Api.Models;

public class UserSettings
{
    /// <summary>Owner's user id (the Identity user id, AspNetUsers.Id).</summary>
    public string UserId { get; set; } = "";
    /// <summary>Frontend settings (theme, reminder time, seen badges …) stored as JSON.</summary>
    public string DataJson { get; set; } = "{}";
    /// <summary>IANA time zone, e.g. "Asia/Kolkata". Decides the user's "today". Null until the app sets it.</summary>
    public string? TimeZone { get; set; }
    /// <summary>The last date (the user's own) whose reminder is dealt with: sent, or not needed.</summary>
    public DateOnly? LastReminderDate { get; set; }
}
