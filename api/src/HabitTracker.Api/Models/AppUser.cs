using Microsoft.AspNetCore.Identity;

namespace HabitTracker.Api.Models;

/// <summary>A user account. Email is the user name. Password hashing, roles and lockout come from ASP.NET Core Identity.</summary>
public class AppUser : IdentityUser
{
    public string? DisplayName { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public static class Roles
{
    public const string Admin = "Admin";
    public const string User = "User";
    public static readonly string[] All = [Admin, User];
}
