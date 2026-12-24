using HabitTracker.Api.Data;
using HabitTracker.Api.Email;
using HabitTracker.Api.Infrastructure;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace HabitTracker.Api.Auth;

public static class AuthSetup
{
    public const string SessionCookie = "ht_session";
    public const string CsrfCookie = "ht_csrf";
    public const string CsrfHeader = "X-CSRF-TOKEN";

    /// <summary>
    /// ASP.NET Core Identity (users, password hashing, roles, lockout) with cookie sign-in,
    /// sessions stored in the database, and CSRF tokens.
    /// </summary>
    public static IServiceCollection AddAppAuth(this IServiceCollection services, IWebHostEnvironment env)
    {
        // Browsers send Secure cookies only over HTTPS. Allow plain HTTP for local development and tests only.
        var secure = env.IsProduction() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;

        // Keys that encrypt the cookies live in the database, so sign-ins survive restarts and work across servers.
        services.AddDataProtection()
            .PersistKeysToDbContext<AppDb>()
            .SetApplicationName("HabitTracker");

        services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddIdentityCookies();

        services.AddIdentityCore<AppUser>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AppDb>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        // Password-reset links by email.
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = PasswordResetMailer.LinkLifetime);
        services.AddSingleton<MailSettings>();
        services.AddSingleton<IMailSender, SmtpMailSender>();
        services.AddSingleton<PasswordResetMailer>();
        services.AddHostedService(s => s.GetRequiredService<PasswordResetMailer>());

        services.AddSingleton<DbTicketStore>();
        services.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
            .Configure<DbTicketStore>((o, store) =>
            {
                o.SessionStore = store;
                o.Cookie.Name = SessionCookie;
                o.Cookie.HttpOnly = true;
                o.Cookie.SecurePolicy = secure;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.ExpireTimeSpan = DbTicketStore.Lifetime;
                o.SlidingExpiration = true;
                // This is an API: answer 401/403 instead of redirecting to a login page.
                o.Events.OnRedirectToLogin = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                o.Events.OnRedirectToAccessDenied = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            });

        services.AddAntiforgery(o =>
        {
            o.HeaderName = CsrfHeader;
            o.Cookie.Name = CsrfCookie;
            o.Cookie.SecurePolicy = secure;
            o.Cookie.SameSite = SameSiteMode.Strict;
        });

        services.AddHostedService<SessionCleanupService>();
        return services;
    }

    /// <summary>
    /// Rejects POST/PUT/PATCH/DELETE requests to /api without a valid CSRF token in the X-CSRF-TOKEN header.
    /// Get one from GET /api/auth/csrf (sign-in and register also return a fresh one). Run after UseAuthentication.
    /// </summary>
    public static IApplicationBuilder UseCsrfProtection(this IApplicationBuilder app) =>
        app.Use(async (ctx, next) =>
        {
            var method = ctx.Request.Method;
            var safe = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);
            if (!safe && ctx.Request.Path.StartsWithSegments("/api"))
            {
                var antiforgery = ctx.RequestServices.GetRequiredService<IAntiforgery>();
                if (!await antiforgery.IsRequestValidAsync(ctx))
                {
                    await ApiProblem.Create(StatusCodes.Status400BadRequest,
                        $"Missing or invalid CSRF token. Get one from GET /api/auth/csrf and send it in the {CsrfHeader} header.")
                        .ExecuteAsync(ctx);
                    return;
                }
            }
            await next(ctx);
        });

    /// <summary>
    /// Creates the Admin and User roles, and the first admin account when Admin:Email and Admin:Password
    /// are configured (user secrets or environment variables). An existing account with that email is
    /// given the Admin role; its password is left alone.
    /// </summary>
    public static async Task SeedRolesAndAdminAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role))
                Check(await roles.CreateAsync(new IdentityRole(role)), $"create role {role}");

        var email = app.Configuration["Admin:Email"];
        var password = app.Configuration["Admin:Password"];
        if (string.IsNullOrWhiteSpace(email))
            return;

        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var admin = await users.FindByEmailAsync(email);
        if (admin is null)
        {
            if (string.IsNullOrWhiteSpace(password))
                throw new InvalidOperationException("Admin:Email is set but Admin:Password is not. Set both to create the first admin.");
            var time = scope.ServiceProvider.GetRequiredService<TimeProvider>();
            admin = new AppUser { UserName = email, Email = email, DisplayName = "Admin", CreatedAt = time.GetUtcNow() };
            Check(await users.CreateAsync(admin, password), "create the admin account");
        }
        foreach (var role in Roles.All)
            if (!await users.IsInRoleAsync(admin, role))
                Check(await users.AddToRoleAsync(admin, role), $"add the admin to {role}");
    }

    private static void Check(IdentityResult result, string what)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Could not {what}: {string.Join(" ", result.Errors.Select(e => e.Description))}");
    }
}
