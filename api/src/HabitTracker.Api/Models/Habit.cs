namespace HabitTracker.Api.Models;

public class Habit
{
    public string Id { get; set; } = "";
    /// <summary>Auth0 subject claim (e.g. "auth0|abc123"). Scopes rows to one user.</summary>
    public string UserId { get; set; } = "";
    public string Emoji { get; set; } = "";
    public string Name { get; set; } = "";
    public int Goal { get; set; }
    public int Order { get; set; }
}
