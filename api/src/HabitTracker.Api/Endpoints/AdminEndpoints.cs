using System.Security.Claims;
using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Infrastructure;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Endpoints;

/// <summary>
/// User Management and the User Progress Dashboard. Mapped on /api/admin, Admin role only.
/// <list type="bullet">
/// <item>Deactivating a user locks the account with no end date and ends their sessions.</item>
/// <item>Changing a role or password also ends the user's sessions, so the change applies at once.</item>
/// <item>Admins can't deactivate, delete or demote themselves, so the app can't be left without an admin by accident.</item>
/// </list>
/// </summary>
public static class AdminEndpoints
{
    /// <summary>Lockout end used to mark a deactivated account.</summary>
    public static readonly DateTimeOffset Deactivated = DateTimeOffset.MaxValue;

    public static bool IsDeactivated(AppUser u) => u.LockoutEnd is { } end && end >= Deactivated.AddYears(-1);

    public static RouteGroupBuilder MapAdminEndpoints(this RouteGroupBuilder g)
    {
        g.MapGet("/users", async (AppDb db, TimeProvider time) => Results.Ok(await SummariesAsync(db, time, null)));

        // Everything, password hashes included, for the one-way sync to a local database (Data/CloudSync.cs).
        g.MapGet("/export", async (ClaimsPrincipal me, AppDb db, TimeProvider time, HttpContext ctx, ILoggerFactory logs) =>
        {
            logs.CreateLogger(typeof(AdminEndpoints)).LogWarning("Full data export by admin {UserId}.", me.UserId());
            ctx.Response.Headers.CacheControl = "no-store";
            return Results.Ok(await CloudSync.ExportAsync(db, time));
        });

        g.MapGet("/users/{id}", async (string id, AppDb db, UserClock clock, TimeProvider time) =>
        {
            var summary = (await SummariesAsync(db, time, id)).SingleOrDefault();
            if (summary is null) return NotFound();

            var habits = await db.Habits.Where(h => h.UserId == id)
                .OrderBy(h => h.ArchivedAt != null).ThenBy(h => h.Order).ThenBy(h => h.Name)
                .ToListAsync();
            return Results.Ok(new AdminUserDetailDto(
                summary,
                habits.Select(h => h.ToDto()).ToList(),
                await ProgressEndpoints.BuildAsync(db, clock, id),
                await StatsEndpoints.BuildAsync(db, clock, id, 12, 12)));
        });

        g.MapPost("/users", async ([FromBody] CreateUserRequest? req, UserManager<AppUser> users, AppDb db, TimeProvider time) =>
        {
            var errors = new Validation.Errors();
            if (string.IsNullOrWhiteSpace(req?.Email)) errors.Add("email", "email is required.");
            if (string.IsNullOrEmpty(req?.Password)) errors.Add("password", "password is required.");
            if (req?.DisplayName is { Length: > 100 }) errors.Add("displayName", "displayName must be at most 100 characters.");
            if (errors.Any) return Validation.Problem("User details are invalid.", errors);

            var email = req!.Email!.Trim();
            var user = new AppUser
            {
                UserName = email,
                Email = email,
                DisplayName = Clean(req.DisplayName),
                CreatedAt = time.GetUtcNow(),
            };
            var created = await users.CreateAsync(user, req.Password!);
            if (!created.Succeeded)
                return IdentityProblem(created, "User details are invalid.");

            await users.AddToRoleAsync(user, Roles.User);
            if (req.Admin == true)
                await users.AddToRoleAsync(user, Roles.Admin);

            var summary = (await SummariesAsync(db, time, user.Id)).Single();
            return Results.Created($"/api/admin/users/{user.Id}", summary);
        });

        // Edit email and display name. Email is also the sign-in name.
        g.MapPut("/users/{id}", async (string id, [FromBody] UpdateUserRequest? req, UserManager<AppUser> users, AppDb db, TimeProvider time) =>
        {
            var user = await users.FindByIdAsync(id);
            if (user is null) return NotFound();
            if (req is null) return Validation.Problem("A body is required.");
            if (req.DisplayName is { Length: > 100 })
                return Validation.Problem("displayName must be at most 100 characters.");

            if (req.Email is not null)
            {
                var email = req.Email.Trim();
                if (email.Length == 0) return Validation.Problem("email can't be empty.");
                if (!string.Equals(email, user.Email, StringComparison.OrdinalIgnoreCase) && await users.FindByEmailAsync(email) is not null)
                    return ApiProblem.Conflict("Another account already uses this email.");
                var setEmail = await users.SetEmailAsync(user, email);
                if (!setEmail.Succeeded) return IdentityProblem(setEmail, "email is invalid.");
                var setName = await users.SetUserNameAsync(user, email);
                if (!setName.Succeeded) return IdentityProblem(setName, "email is invalid.");
            }
            if (req.DisplayName is not null)
            {
                user.DisplayName = Clean(req.DisplayName);
                await users.UpdateAsync(user);
            }
            return Results.Ok((await SummariesAsync(db, time, id)).Single());
        });

        // Make a user an admin, or a plain user. Everyone keeps the User role.
        g.MapPut("/users/{id}/role", async (string id, [FromBody] SetRoleRequest? req, ClaimsPrincipal me, UserManager<AppUser> users, AppDb db, TimeProvider time) =>
        {
            var user = await users.FindByIdAsync(id);
            if (user is null) return NotFound();
            if (req is null) return Validation.Problem("admin (true or false) is required.");
            if (!req.Admin && id == me.UserId())
                return ApiProblem.Conflict("You can't remove your own Admin role. Ask another admin.");

            if (!await users.IsInRoleAsync(user, Roles.User)) await users.AddToRoleAsync(user, Roles.User);
            var isAdmin = await users.IsInRoleAsync(user, Roles.Admin);
            if (req.Admin && !isAdmin) await users.AddToRoleAsync(user, Roles.Admin);
            if (!req.Admin && isAdmin) await users.RemoveFromRoleAsync(user, Roles.Admin);
            if (req.Admin != isAdmin)
                await EndSessionsAsync(db, users, user); // their sign-in holds the old roles

            return Results.Ok((await SummariesAsync(db, time, id)).Single());
        });

        g.MapPost("/users/{id}/deactivate", async (string id, ClaimsPrincipal me, UserManager<AppUser> users, AppDb db, TimeProvider time) =>
        {
            var user = await users.FindByIdAsync(id);
            if (user is null) return NotFound();
            if (id == me.UserId()) return ApiProblem.Conflict("You can't deactivate your own account.");

            await users.SetLockoutEnabledAsync(user, true);
            await users.SetLockoutEndDateAsync(user, Deactivated);
            await EndSessionsAsync(db, users, user);
            return Results.Ok((await SummariesAsync(db, time, id)).Single());
        });

        // Reactivates a deactivated account, and also clears a temporary lockout after failed sign-ins.
        g.MapPost("/users/{id}/activate", async (string id, UserManager<AppUser> users, AppDb db, TimeProvider time) =>
        {
            var user = await users.FindByIdAsync(id);
            if (user is null) return NotFound();

            await users.SetLockoutEndDateAsync(user, null);
            await users.ResetAccessFailedCountAsync(user);
            return Results.Ok((await SummariesAsync(db, time, id)).Single());
        });

        // Sets a new password (there is no email yet, so the admin tells the user). Ends their sessions.
        g.MapPost("/users/{id}/reset-password", async (string id, [FromBody] ResetPasswordRequest? req, UserManager<AppUser> users, AppDb db) =>
        {
            var user = await users.FindByIdAsync(id);
            if (user is null) return NotFound();
            if (string.IsNullOrEmpty(req?.Password)) return Validation.Problem("password is required.");

            var token = await users.GeneratePasswordResetTokenAsync(user);
            var reset = await users.ResetPasswordAsync(user, token, req.Password);
            if (!reset.Succeeded) return IdentityProblem(reset, "The new password is invalid.");

            await users.ResetAccessFailedCountAsync(user);
            if (!IsDeactivated(user)) await users.SetLockoutEndDateAsync(user, null);
            await EndSessionsAsync(db, users, user);
            return Results.NoContent();
        });

        // Deletes the account and everything in it: habits, ticks, settings, sessions and push devices. Can't be undone.
        g.MapDelete("/users/{id}", async (string id, ClaimsPrincipal me, UserManager<AppUser> users, AppDb db) =>
        {
            var user = await users.FindByIdAsync(id);
            if (user is null) return NotFound();
            if (id == me.UserId()) return ApiProblem.Conflict("You can't delete your own account.");

            // All-or-nothing, retried as a whole on a transient SQL error.
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync();
                await db.Checks.Where(c => c.UserId == id).ExecuteDeleteAsync();
                await db.Habits.Where(h => h.UserId == id).ExecuteDeleteAsync();
                await db.Settings.Where(s => s.UserId == id).ExecuteDeleteAsync();
                await db.Sessions.Where(s => s.UserId == id).ExecuteDeleteAsync();
                await db.PushDevices.Where(d => d.UserId == id).ExecuteDeleteAsync();
                var deleted = await users.DeleteAsync(user);
                if (!deleted.Succeeded)
                    throw new InvalidOperationException("Could not delete the user: " + string.Join(" ", deleted.Errors.Select(e => e.Description)));
                await tx.CommitAsync();
            });
            return Results.NoContent();
        });

        g.MapGet("/dashboard", async (AppDb db, UserClock clock, TimeProvider time) =>
            Results.Ok(await AdminDashboard.BuildAsync(db, clock, time)));

        return g;
    }

    /// <summary>Ends every session of the user, with the reminders to those devices, and invalidates sign-ins made before now.</summary>
    internal static async Task EndSessionsAsync(AppDb db, UserManager<AppUser> users, AppUser user)
    {
        await users.UpdateSecurityStampAsync(user);
        await db.Sessions.Where(s => s.UserId == user.Id).ExecuteDeleteAsync();
        await db.PushDevices.Where(d => d.UserId == user.Id).ExecuteDeleteAsync();
    }

    /// <summary>User summaries for the list (one user when <paramref name="onlyId"/> is given), newest first.</summary>
    private static async Task<List<AdminUserDto>> SummariesAsync(AppDb db, TimeProvider time, string? onlyId)
    {
        var now = time.GetUtcNow();
        var usersQuery = db.Users.AsNoTracking();
        if (onlyId is not null) usersQuery = usersQuery.Where(u => u.Id == onlyId);
        var users = await usersQuery.ToListAsync();
        var ids = users.Select(u => u.Id).ToList();

        var roles = (await (from ur in db.UserRoles
                            join r in db.Roles on ur.RoleId equals r.Id
                            where ids.Contains(ur.UserId)
                            select new { ur.UserId, r.Name }).ToListAsync())
            .ToLookup(x => x.UserId, x => x.Name!);
        var habits = (await db.Habits.Where(h => ids.Contains(h.UserId) && h.ArchivedAt == null)
                .GroupBy(h => h.UserId).Select(x => new { x.Key, Count = x.Count() }).ToListAsync())
            .ToDictionary(x => x.Key, x => x.Count);
        var ticks = (await db.Checks.Where(c => ids.Contains(c.UserId))
                .GroupBy(c => c.UserId).Select(x => new { x.Key, Count = x.Count(), Last = x.Max(c => c.CheckDate) }).ToListAsync())
            .ToDictionary(x => x.Key);
        var sessions = (await db.Sessions.Where(s => ids.Contains(s.UserId) && s.ExpiresAt > now)
                .GroupBy(s => s.UserId).Select(x => new { x.Key, Count = x.Count() }).ToListAsync())
            .ToDictionary(x => x.Key, x => x.Count);

        return users
            .OrderByDescending(u => u.CreatedAt)
            .Select(u =>
            {
                var t = ticks.GetValueOrDefault(u.Id);
                var deactivated = IsDeactivated(u);
                return new AdminUserDto(
                    u.Id, u.Email!, u.DisplayName,
                    [.. roles[u.Id].Order(StringComparer.Ordinal)],
                    u.CreatedAt,
                    deactivated,
                    !deactivated && u.LockoutEnd > now ? u.LockoutEnd : null,
                    habits.GetValueOrDefault(u.Id),
                    t?.Count ?? 0,
                    t?.Last.ToString("yyyy-MM-dd"),
                    sessions.GetValueOrDefault(u.Id));
            })
            .ToList();
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static IResult NotFound() => ApiProblem.NotFound("User not found.");

    private static IResult IdentityProblem(IdentityResult result, string message)
    {
        if (result.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
            return ApiProblem.Conflict("Another account already uses this email.");
        var errors = new Validation.Errors();
        foreach (var e in result.Errors)
            errors.Add(e.Code.StartsWith("Password", StringComparison.Ordinal) ? "password" : "email", e.Description);
        return Validation.Problem(message, errors);
    }
}
