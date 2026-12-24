using System.Security.Claims;
using HabitTracker.Api.Auth;
using HabitTracker.Api.Data;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Email;
using HabitTracker.Api.Infrastructure;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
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

        // Emails a reset link. The answer is the same whether or not the address has an account.
        g.MapPost("/forgot-password", ([FromBody] ForgotPasswordRequest? req, MailSettings mail, PasswordResetMailer mailer) =>
        {
            if (string.IsNullOrWhiteSpace(req?.Email) || req.Email.Length > 256)
                return Validation.Problem("email is required.");
            if (!mail.IsConfigured)
                return ApiProblem.Create(StatusCodes.Status503ServiceUnavailable,
                    "Password reset by email isn't set up yet. Ask the admin to reset your password.");
            mailer.Request(req.Email.Trim());
            return Results.NoContent();
        });

        // Sets a new password with the link from that email. Ends every session, as whoever knew the old password may be signed in.
        g.MapPost("/reset-password", async ([FromBody] NewPasswordRequest? req, UserManager<AppUser> users, AppDb db) =>
        {
            if (string.IsNullOrEmpty(req?.Password))
                return Validation.Problem("password is required.");
            var user = string.IsNullOrEmpty(req.User) ? null : await users.FindByIdAsync(req.User);
            if (user is null || string.IsNullOrEmpty(req.Token) || AdminEndpoints.IsDeactivated(user))
                return DeadLink();

            var reset = await users.ResetPasswordAsync(user, req.Token, req.Password);
            if (!reset.Succeeded)
                return reset.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken))
                    ? DeadLink()
                    : Validation.Problem("The new password is invalid.", ToErrors(reset));

            await users.ResetAccessFailedCountAsync(user);
            await users.SetLockoutEndDateAsync(user, null);
            await AdminEndpoints.EndSessionsAsync(db, users, user);
            return Results.NoContent();
        });

        // Changes the password of the signed-in user, who stays signed in here and is signed out everywhere else.
        g.MapPost("/change-password", async (
            HttpContext ctx,
            [FromBody] ChangePasswordRequest? req,
            UserManager<AppUser> users,
            SignInManager<AppUser> signIn,
            AppDb db) =>
        {
            if (string.IsNullOrEmpty(req?.CurrentPassword) || string.IsNullOrEmpty(req.NewPassword))
                return Validation.Problem("currentPassword and newPassword are required.");
            var user = await users.GetUserAsync(ctx.User);
            if (user is null)
                return Results.Unauthorized();

            // Wrong guesses count like failed sign-ins, so an open session can't be used to find the password.
            var check = await signIn.CheckPasswordSignInAsync(user, req.CurrentPassword, lockoutOnFailure: true);
            if (check.IsLockedOut)
                return ApiProblem.Create(StatusCodes.Status403Forbidden, "Too many wrong passwords. Try again in 15 minutes.");
            if (!check.Succeeded)
                return Validation.Problem("The current password is wrong.");

            var changed = await users.ChangePasswordAsync(user, req.CurrentPassword, req.NewPassword);
            if (!changed.Succeeded)
                return Validation.Problem("The new password is invalid.", ToErrors(changed));

            var here = (await ctx.AuthenticateAsync(IdentityConstants.ApplicationScheme)).Properties?.Items[DbTicketStore.SessionIdItem];
            await signIn.RefreshSignInAsync(user);
            await db.Sessions.Where(s => s.UserId == user.Id && s.Id != here).ExecuteDeleteAsync();
            // This device adds itself again.
            await db.PushDevices.Where(d => d.UserId == user.Id).ExecuteDeleteAsync();
            return Results.NoContent();
        }).RequireAuthorization();

        g.MapGet("/me", async (ClaimsPrincipal principal, UserManager<AppUser> users) =>
        {
            var user = await users.GetUserAsync(principal);
            return user is null ? Results.Unauthorized() : Results.Ok(await ToDtoAsync(user, users));
        }).RequireAuthorization();

        return g;
    }

    private static IResult DeadLink() =>
        Validation.Problem("This link has expired or was already used. Ask for a new one.");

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
