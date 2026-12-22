using HabitTracker.Api.Auth;
using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Endpoints;
using HabitTracker.Api.Infrastructure;
using HabitTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Database: SQL Server by default. On a machine without it, use a local SQLite file:
//   dotnet user-secrets set "Database:Provider" "Sqlite"
var dbProvider = builder.Configuration["Database:Provider"] ?? "SqlServer";
var useSqlite = dbProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase);
if (!useSqlite && !dbProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException(
        $"Database:Provider '{dbProvider}' is not supported. Use 'SqlServer' or 'Sqlite'.");

builder.Services.AddDbContext<AppDb>(opt =>
{
    if (useSqlite)
        opt.UseSqlite(builder.Configuration.GetConnectionString("Sqlite"));
    else
        // Retries transient errors, e.g. while a paused Azure SQL free database wakes up (can take a minute).
        opt.UseSqlServer(builder.Configuration.GetConnectionString("Default"),
            sql => sql.EnableRetryOnFailure(maxRetryCount: 6, maxRetryDelay: TimeSpan.FromSeconds(30), errorNumbersToAdd: null));
});

// Sign-in: ASP.NET Core Identity with sessions stored in the database (see Auth/AuthSetup.cs).
// The first admin account comes from Admin:Email and Admin:Password, e.g.
//   dotnet user-secrets set "Admin:Email" "you@example.com"
//   dotnet user-secrets set "Admin:Password" "<a strong password>"
builder.Services.AddAppAuth(builder.Environment);
builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173"];

builder.Services.AddCors(opt => opt.AddDefaultPolicy(p =>
    p.WithOrigins(allowedOrigins)
     .AllowAnyHeader()
     .AllowAnyMethod()
     // The session cookie must be sent when the frontend runs on another port in development.
     .AllowCredentials()));

// Clock: tests swap TimeProvider for a fixed one.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<UserClock>();

builder.Services.AddOpenApi();

builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();
if (!app.Environment.IsDevelopment())
    app.UseHsts();

// In production the API also serves the built web app (web/dist, copied into wwwroot by the deploy
// workflow), so the app and API share one address and the session cookie stays first-party.
var webFiles = new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        // Hashed files under assets/ never change; the page and service worker must always be fresh.
        ctx.Context.Response.Headers.CacheControl = ctx.File.Name.EndsWith(".html") || ctx.File.Name == "sw.js"
            ? "no-cache"
            : ctx.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "public, max-age=3600";
    },
};
app.UseDefaultFiles();
app.UseStaticFiles(webFiles);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

using (var scope = app.Services.CreateScope())
{
    var database = scope.ServiceProvider.GetRequiredService<AppDb>().Database;
    // The migrations are SQL Server specific, so SQLite builds its tables from the
    // model instead. After changing a model, delete habittracker.db to recreate it.
    if (useSqlite)
        database.EnsureCreated();
    else
        database.Migrate();
}

await app.SeedRolesAndAdminAsync();

app.UseCors();
app.UseAuthentication();
app.UseCsrfProtection();
app.UseAuthorization();

// For uptime checks and the deploy workflow. Doesn't touch the database, so it won't wake a paused one.
app.MapGet("/api/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

app.MapGroup("/api/auth").MapAuthEndpoints();

app.MapGroup("/api")
   .RequireAuthorization()
   .MapDataEndpoints()
   .MapHabitsEndpoints()
   .MapChecksEndpoints()
   .MapSettingsEndpoints()
   .MapTodayEndpoints()
   .MapProgressEndpoints()
   .MapStatsEndpoints();

// Admin only: User Management and the User Progress Dashboard.
app.MapGroup("/api/admin")
   .RequireAuthorization(p => p.RequireRole(Roles.Admin))
   .MapAdminEndpoints();

// Unknown /api routes get a JSON 404; any other path gets the web app (it has no server-side routes).
app.MapFallback("/api/{**path}", () => ApiProblem.NotFound("No such API route."));
app.MapFallbackToFile("index.html", webFiles);

app.Run();

// Lets the integration tests start the app with WebApplicationFactory<Program>.
public partial class Program;
