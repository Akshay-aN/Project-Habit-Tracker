namespace HabitTracker.Api.Dtos;

public record RegisterRequest(string? Email, string? Password, string? DisplayName);

public record LoginRequest(string? Email, string? Password, bool? RememberMe);

public record AuthUserDto(string Id, string Email, string? DisplayName, string[] Roles);

/// <summary>
/// Returned by register and login. The CSRF token changes when you sign in,
/// so use this one for the following POST/PUT/DELETE requests.
/// </summary>
public record AuthResultDto(AuthUserDto User, string CsrfToken);

public record CsrfDto(string Token);
