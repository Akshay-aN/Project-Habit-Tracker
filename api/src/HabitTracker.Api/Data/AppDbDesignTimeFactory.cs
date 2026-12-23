using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HabitTracker.Api.Data;

/// <summary>
/// Used only by `dotnet ef` (migrations). They build the contexts directly, so creating a
/// migration doesn't need the app's sign-in settings or a running database.
/// Every model change needs a migration for both providers:
///   dotnet ef migrations add Name --context AppDb
///   dotnet ef migrations add Name --context SqliteAppDb --output-dir Migrations/Sqlite
/// </summary>
public sealed class AppDbDesignTimeFactory : IDesignTimeDbContextFactory<AppDb>
{
    public AppDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDb>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=HabitTracker;Trusted_Connection=True;TrustServerCertificate=True")
            .Options);
}

public sealed class SqliteAppDbDesignTimeFactory : IDesignTimeDbContextFactory<SqliteAppDb>
{
    public SqliteAppDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SqliteAppDb>()
            .UseSqlite("Data Source=design-time.db")
            .Options);
}
