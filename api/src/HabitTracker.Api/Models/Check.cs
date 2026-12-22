namespace HabitTracker.Api.Models;

public class Check
{
    /// <summary>Auth0 subject claim.</summary>
    public string UserId { get; set; } = "";
    public string HabitId { get; set; } = "";
    public DateOnly CheckDate { get; set; }
}
