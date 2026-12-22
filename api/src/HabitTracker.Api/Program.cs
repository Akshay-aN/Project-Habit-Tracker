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
        opt.UseSqlServer(builder.Configuration.GetConnectionString("Default"));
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

app.Run();

// Lets the integration tests start the app with WebApplicationFactory<Program>.
public partial class Program;
