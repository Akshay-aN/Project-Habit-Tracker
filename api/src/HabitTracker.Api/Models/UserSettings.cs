namespace HabitTracker.Api.Models;

public class UserSettings
{
    /// <summary>Auth0 subject claim.</summary>
    public string UserId { get; set; } = "";
    public string DataJson { get; set; } = "{}";
}
