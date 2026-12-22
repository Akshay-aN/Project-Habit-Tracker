using System.Security.Claims;

namespace HabitTracker.Api.Endpoints;

internal static class ClaimsExt
{
    /// <summary>The signed-in user's id (AspNetUsers.Id), from the session's NameIdentifier claim.</summary>
    public static string UserId(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("The sign-in has no user id.");
}
