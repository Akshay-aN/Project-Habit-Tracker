using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HabitTracker.Api.Data;

/// <summary>
/// Used only by `dotnet ef` (migrations). It builds the context directly, so creating a
/// migration doesn't need the app's sign-in settings or a running database.
/// Migrations target SQL Server; SQLite builds its tables from the model instead.
/// </summary>
public sealed class AppDbDesignTimeFactory : IDesignTimeDbContextFactory<AppDb>
{
    public AppDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDb>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=HabitTracker;Trusted_Connection=True;TrustServerCertificate=True")
            .Options);
}
