using System.Security.Claims;
using HabitTracker.Api.Data;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Infrastructure;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Endpoints;

/// <summary>Sign-up, sign-in and sign-out. Mapped on /api/auth; only some routes need a signed-in user.</summary>
public static class AuthEndpoints
{
    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder g)
    {
        // A CSRF token for the X-CSRF-TOKEN header. Needed before the first POST (register or login).
        g.MapGet("/csrf", (HttpContext ctx, IAntiforgery antiforgery) =>
            Results.Ok(new CsrfDto(antiforgery.GetAndStoreTokens(ctx).RequestToken!)));

        // Open sign-up: anyone can create an account. New accounts get the User role and are signed in.
        g.MapPost("/register", async (
            HttpContext ctx,
            [FromBody] RegisterRequest? req,
            UserManager<AppUser> users,
            SignInManager<AppUser> signIn,
            IAntiforgery antiforgery,
            TimeProvider time) =>
        {
            var errors = new Validation.Errors();
            if (string.IsNullOrWhiteSpace(req?.Email))
                errors.Add("email", "email is required.");
            if (string.IsNullOrEmpty(req?.Password))
                errors.Add("password", "password is required.");
            if (req?.DisplayName is { Length: > 100 })
                errors.Add("displayName", "displayName must be at most 100 characters.");
            if (errors.Any)
                return Validation.Problem("Registration details are invalid.", errors);

            var email = req!.Email!.Trim();
            var user = new AppUser
            {
                UserName = email,
                Email = email,
                DisplayName = string.IsNullOrWhiteSpace(req.DisplayName) ? null : req.DisplayName.Trim(),
                CreatedAt = time.GetUtcNow(),
            };

            var created = await users.CreateAsync(user, req.Password!);
            if (!created.Succeeded)
            {
                if (created.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
                    return ApiProblem.Conflict("An account with this email already exists.");
                return Validation.Problem("Registration details are invalid.", ToErrors(created));
            }

            var role = await users.AddToRoleAsync(user, Roles.User);
            if (!role.Succeeded)
                throw new InvalidOperationException("Could not give the new account the User role.");

            await signIn.SignInAsync(user, isPersistent: true);
            return Results.Created("/api/auth/me", await SignedInResultAsync(ctx, user, users, signIn, antiforgery));
        });

        g.MapPost("/login", async (
            HttpContext ctx,
            [FromBody] LoginRequest? req,
            UserManager<AppUser> users,
            SignInManager<AppUser> signIn,
            IAntiforgery antiforgery) =>
        {
            if (string.IsNullOrWhiteSpace(req?.Email) || string.IsNullOrEmpty(req.Password))
                return Validation.Problem("email and password are required.");

            var user = await users.FindByEmailAsync(req.Email.Trim());
            if (user is null)
                return WrongCredentials();

            var result = await signIn.PasswordSignInAsync(user, req.Password, isPersistent: req.RememberMe ?? true, lockoutOnFailure: true);
            if (result.IsLockedOut)
                return ApiProblem.Create(StatusCodes.Status403Forbidden, AdminEndpoints.IsDeactivated(user)
                    ? "This account has been deactivated. Ask the admin to reactivate it."
                    : "Too many wrong passwords. This account is locked for 15 minutes.");
            if (!result.Succeeded)
                return WrongCredentials();

            return Results.Ok(await SignedInResultAsync(ctx, user, users, signIn, antiforgery));
        });

        // Ends this session. Get a new CSRF token afterwards (GET /api/auth/csrf).
        g.MapPost("/logout", async (SignInManager<AppUser> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.NoContent();
        });

        // Ends every session of this user, on all devices, and their reminders with them.
        // (A device adds itself again when the user signs in there.)
        g.MapPost("/logout-all", async (ClaimsPrincipal user, AppDb db, SignInManager<AppUser> signIn) =>
        {
            var userId = user.UserId();
            await db.Sessions.Where(s => s.UserId == userId).ExecuteDeleteAsync();
            await db.PushDevices.Where(d => d.UserId == userId).ExecuteDeleteAsync();
            await signIn.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization();

        g.MapGet("/me", async (ClaimsPrincipal principal, UserManager<AppUser> users) =>
        {
            var user = await users.GetUserAsync(principal);
            return user is null ? Results.Unauthorized() : Results.Ok(await ToDtoAsync(user, users));
        }).RequireAuthorization();

        return g;
    }

    private static IResult WrongCredentials() =>
        ApiProblem.Create(StatusCodes.Status401Unauthorized, "Email or password is wrong.");

    private static async Task<AuthUserDto> ToDtoAsync(AppUser user, UserManager<AppUser> users) =>
        new(user.Id, user.Email!, user.DisplayName, [.. await users.GetRolesAsync(user)]);

    /// <summary>
    /// The user plus a CSRF token for the new sign-in. Tokens are tied to the signed-in user,
    /// so the one fetched before signing in stops working.
    /// </summary>
    private static async Task<AuthResultDto> SignedInResultAsync(
        HttpContext ctx, AppUser user, UserManager<AppUser> users, SignInManager<AppUser> signIn, IAntiforgery antiforgery)
    {
        ctx.User = await signIn.CreateUserPrincipalAsync(user);
        var token = antiforgery.GetAndStoreTokens(ctx).RequestToken!;
        return new AuthResultDto(await ToDtoAsync(user, users), token);
    }

    private static Dictionary<string, List<string>> ToErrors(IdentityResult result)
    {
        var errors = new Validation.Errors();
        foreach (var e in result.Errors)
            errors.Add(e.Code.StartsWith("Password", StringComparison.Ordinal) ? "password" : "email", e.Description);
        return errors.Map;
    }
}
