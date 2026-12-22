namespace HabitTracker.Api.Models;

public class Check
{
    /// <summary>The Identity user id (AspNetUsers.Id).</summary>
    public string UserId { get; set; } = "";
    public string HabitId { get; set; } = "";
    public DateOnly CheckDate { get; set; }
}
