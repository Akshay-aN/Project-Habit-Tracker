using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Data;

/// <summary>Start-up checks for the SQLite database file.</summary>
public static class SqliteSetup
{
    /// <summary>Creates the folder the database file goes in (e.g. /home/data on Azure) if it's missing.</summary>
    public static void EnsureFolder(string connectionString)
    {
        var file = new SqliteConnectionStringBuilder(connectionString).DataSource;
        if (string.IsNullOrEmpty(file) || file == ":memory:")
            return;
        var folder = Path.GetDirectoryName(Path.GetFullPath(file));
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);
    }

    /// <summary>
    /// Earlier versions built SQLite tables without migrations. Such a file has the tables but no
    /// migration history, so migrating it would fail half way; stop with a clear message instead.
    /// </summary>
    public static void RejectUnmigratedFile(AppDb db)
    {
        var tables = db.Database
            .SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master WHERE type = 'table' AND name IN ('AspNetUsers', '__EFMigrationsHistory')")
            .ToList();
        if (tables.Contains("AspNetUsers") && !tables.Contains("__EFMigrationsHistory"))
            throw new InvalidOperationException(
                "The SQLite database was created by an older version of the app, without migrations. " +
                $"Move or delete it ({db.Database.GetDbConnection().DataSource}) and start again; " +
                "an empty database is created in its place.");
    }
}
