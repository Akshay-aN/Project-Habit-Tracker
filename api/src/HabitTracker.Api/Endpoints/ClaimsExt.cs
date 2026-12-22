using System.Security.Claims;

namespace HabitTracker.Api.Endpoints;

internal static class ClaimsExt
{
    /// <summary>
    /// The Auth0 subject claim (sub), e.g. "auth0|abc123". JwtBearer is
    /// configured with MapInboundClaims = false, so we read "sub" directly.
    /// </summary>
    public static string UserId(this ClaimsPrincipal user) =>
        user.FindFirstValue("sub")
            ?? throw new InvalidOperationException("JWT is missing the 'sub' claim.");
}
