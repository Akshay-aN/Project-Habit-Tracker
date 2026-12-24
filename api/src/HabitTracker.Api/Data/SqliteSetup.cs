using System.Globalization;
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

    /// <summary>A start-up's migrations take seconds, so a lock older than this was left by one that was cut off.</summary>
    public static readonly TimeSpan MigrationLockMax = TimeSpan.FromMinutes(1);

    /// <summary>
    /// EF Core marks the file as "being migrated" with a row in __EFMigrationsLock. If the app is stopped
    /// at that moment the row stays, and every later start would wait for it forever. Gives another
    /// instance time to finish, then removes the row. An unfinished migration was rolled back by SQLite.
    /// </summary>
    public static void ClearLeftoverMigrationLock(AppDb db, TimeProvider time, ILogger logger)
    {
        var exists = db.Database
            .SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND name = '__EFMigrationsLock'")
            .Single() > 0;
        while (exists)
        {
            var since = db.Database.SqlQueryRaw<string>("SELECT Timestamp AS Value FROM __EFMigrationsLock").ToList().FirstOrDefault();
            if (since is null)
                return;
            var known = DateTimeOffset.TryParse(since, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var from);
            if (!known || time.GetUtcNow() - from > MigrationLockMax)
            {
                logger.LogWarning("Removing a database migration lock left by an earlier start ({Since})", since);
                db.Database.ExecuteSqlRaw("DELETE FROM __EFMigrationsLock WHERE Timestamp = {0}", since);
                return;
            }
            Thread.Sleep(TimeSpan.FromSeconds(2));
        }
    }
}
