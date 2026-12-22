using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Endpoints;
using HabitTracker.Api.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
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

// Auth0 configuration.
// Development: dotnet user-secrets set "Auth0:Domain" "<tenant>.auth0.com"
//              dotnet user-secrets set "Auth0:Audience" "<api-identifier>"
// Other envs:  set Auth0__Domain and Auth0__Audience environment variables.
var auth0Domain = builder.Configuration["Auth0:Domain"];
var auth0Audience = builder.Configuration["Auth0:Audience"];
if (string.IsNullOrWhiteSpace(auth0Domain))
    throw new InvalidOperationException(
        "Auth0:Domain is not configured. Set it with 'dotnet user-secrets set \"Auth0:Domain\" \"<tenant>.auth0.com\"'.");
if (string.IsNullOrWhiteSpace(auth0Audience))
    throw new InvalidOperationException(
        "Auth0:Audience is not configured. Set it with 'dotnet user-secrets set \"Auth0:Audience\" \"<api-identifier>\"'.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        // Authority tells the handler where to fetch the JWKS and discovery doc.
        opt.Authority = $"https://{auth0Domain}/";
        opt.Audience = auth0Audience;
        // Keep the original JWT claim names (sub, email, ...). The rest of the
        // app reads "sub" directly via ClaimsExt.UserId().
        opt.MapInboundClaims = false;
    });

builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173"];

builder.Services.AddCors(opt => opt.AddDefaultPolicy(p =>
    p.WithOrigins(allowedOrigins)
     .AllowAnyHeader()
     .AllowAnyMethod()));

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

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapGroup("/api")
   .RequireAuthorization()
   .MapDataEndpoints()
   .MapHabitsEndpoints()
   .MapChecksEndpoints()
   .MapSettingsEndpoints()
   .MapTodayEndpoints();

app.Run();

// Lets the integration tests start the app with WebApplicationFactory<Program>.
public partial class Program;
