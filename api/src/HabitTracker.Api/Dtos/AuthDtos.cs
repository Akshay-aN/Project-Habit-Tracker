namespace HabitTracker.Api.Dtos;

public record RegisterRequest(string? Email, string? Password, string? DisplayName);

public record LoginRequest(string? Email, string? Password, bool? RememberMe);

public record ForgotPasswordRequest(string? Email);

/// <summary>User and token come from the link in the password-reset email.</summary>
public record NewPasswordRequest(string? User, string? Token, string? Password);

public record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);

public record AuthUserDto(string Id, string Email, string? DisplayName, string[] Roles);

/// <summary>
/// Returned by register and login. The CSRF token changes when you sign in,
/// so use this one for the following POST/PUT/DELETE requests.
/// </summary>
public record AuthResultDto(AuthUserDto User, string CsrfToken);

public record CsrfDto(string Token);

// ---------- Admin ----------

/// <summary>A user in the admin's list. Deactivated users can't sign in; LockedUntil is a temporary lockout after failed sign-ins.</summary>
public record AdminUserDto(
    string Id, string Email, string? DisplayName, string[] Roles, DateTimeOffset CreatedAt,
    bool Deactivated, DateTimeOffset? LockedUntil, int Habits, int Ticks, string? LastTick, int Sessions);

public record CreateUserRequest(string? Email, string? Password, string? DisplayName, bool? Admin);

public record UpdateUserRequest(string? Email, string? DisplayName);

public record SetRoleRequest(bool Admin);

public record ResetPasswordRequest(string? Password);

/// <summary>One user's full picture for the admin: account, habits (archived too), progress and stats.</summary>
public record AdminUserDetailDto(AdminUserDto User, List<HabitDto> Habits, ProgressDto Progress, StatsDto Stats);

public record DailyCountDto(string Date, int Ticks, int Users);

/// <summary>Usage across all users. Windows are counted back from today (UTC).</summary>
public record UsageDto(
    int Users, int Admins, int Deactivated, int NewUsersLast30Days, int ActiveUsersLast7Days,
    int Habits, int Ticks, List<DailyCountDto> Last30Days);

/// <summary>One user's progress in the dashboard. Completion follows the Stats rules; streaks and badges the Progress rules.</summary>
public record UserProgressRowDto(
    string Id, string Email, string? DisplayName, bool Deactivated, int Habits,
    TallyDto AllTime, TallyDto ThisMonth, int BestCurrentStreak, int PerfectDayStreak,
    int BadgesEarned, int BadgesTotal, int TicksLast30Days, string? LastTick);

public record AdminDashboardDto(string Today, UsageDto Usage, List<UserProgressRowDto> Users);
