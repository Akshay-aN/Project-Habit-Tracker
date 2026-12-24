using HabitTracker.Api.Auth;
using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Endpoints;
using HabitTracker.Api.Infrastructure;
using HabitTracker.Api.Models;
using HabitTracker.Api.Push;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Database: SQL Server (LocalDB) by default for local development; SQLite in production (a file
// next to the API on Azure, see docs/deploy-azure.md). To use SQLite locally:
//   dotnet user-secrets set "Database:Provider" "Sqlite"
var dbProvider = builder.Configuration["Database:Provider"] ?? "SqlServer";
var useSqlite = dbProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase);
if (!useSqlite && !dbProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException(
        $"Database:Provider '{dbProvider}' is not supported. Use 'SqlServer' or 'Sqlite'.");

if (useSqlite)
{
    var sqlite = builder.Configuration.GetConnectionString("Sqlite")
        ?? throw new InvalidOperationException("ConnectionStrings:Sqlite is not set.");
    SqliteSetup.EnsureFolder(sqlite);
    // SqliteAppDb is AppDb with its own (SQLite) migrations; the app asks for AppDb everywhere.
    builder.Services.AddDbContext<AppDb, SqliteAppDb>(opt => opt.UseSqlite(sqlite));
}
else
{
    builder.Services.AddDbContext<AppDb>(opt =>
        // Retries transient errors, e.g. while a paused Azure SQL database wakes up.
        opt.UseSqlServer(builder.Configuration.GetConnectionString("Default"),
            sql => sql.EnableRetryOnFailure(maxRetryCount: 6, maxRetryDelay: TimeSpan.FromSeconds(30), errorNumbersToAdd: null)));
}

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

// Daily reminders (Web Push). Redirects are off: requests go only to the push services PushEndpoints allows.
builder.Services.AddSingleton<PushKeys>();
builder.Services.AddHttpClient<IPushSender, WebPushSender>(c => c.Timeout = TimeSpan.FromSeconds(15))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
    .RemoveAllLoggers(); // they log full addresses, and a device's push address is a secret
builder.Services.AddHostedService<ReminderService>();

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
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    if (useSqlite)
    {
        SqliteSetup.RejectUnmigratedFile(db);
        SqliteSetup.ClearLeftoverMigrationLock(db, TimeProvider.System, app.Logger);
    }
    db.Database.Migrate();
}

// Local development only: replace the local data with a copy of the live data (see Data/CloudSync.cs).
if (app.Environment.IsDevelopment() && CloudSync.IsConfigured(app.Configuration))
    await CloudSync.RunAsync(app.Services, app.Configuration);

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
   .MapPushEndpoints()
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
