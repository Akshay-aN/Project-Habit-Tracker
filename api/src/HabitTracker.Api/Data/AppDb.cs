using HabitTracker.Api.Domain;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HabitTracker.Api.Data;

/// <summary>
/// Identity tables (AspNetUsers, AspNetRoles …), sign-in sessions, the data-protection keys
/// that encrypt cookies, and each user's habits, ticks and settings.
/// </summary>
public class AppDb : IdentityDbContext<AppUser>, IDataProtectionKeyContext
{
    public AppDb(DbContextOptions<AppDb> opt) : base(opt) { }

    /// <summary>For <see cref="SqliteAppDb"/>, which has its own migrations.</summary>
    protected AppDb(DbContextOptions opt) : base(opt) { }

    public DbSet<Habit> Habits => Set<Habit>();
    public DbSet<Check> Checks => Set<Check>();
    public DbSet<UserSettings> Settings => Set<UserSettings>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    // Holds an AspNetUsers.Id (a GUID). There is deliberately no foreign key to AspNetUsers: it would
    // need these columns widened to 450, pushing the Checks key past SQL Server's 900-byte limit.
    // Deleting a user removes their rows in code (Phase 6).
    private const int UserIdMax = 128;

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        // SQLite stores DateTimeOffset as text it can't compare (session expiry needs <=),
        // so store it as a sortable number there. SQL Server uses its native datetimeoffset.
        if (Database.IsSqlite())
            c.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<AppUser>(e =>
        {
            e.Property(u => u.DisplayName).HasMaxLength(100);
        });

        b.Entity<Session>(e =>
        {
            e.HasKey(s => s.Id);
            e.Property(s => s.Id).HasMaxLength(64);
            e.Property(s => s.UserId).HasMaxLength(UserIdMax);
            e.HasIndex(s => s.UserId);
            e.HasIndex(s => s.ExpiresAt);
        });

        b.Entity<Habit>(e =>
        {
            e.HasKey(h => new { h.UserId, h.Id });
            e.Property(h => h.UserId).HasMaxLength(UserIdMax);
            e.Property(h => h.Id).HasMaxLength(64);
            e.Property(h => h.Name).HasMaxLength(128).IsRequired();
            e.Property(h => h.Emoji).HasMaxLength(64);
            // The Today list and month grid only want active habits.
            e.HasIndex(h => new { h.UserId, h.ArchivedAt });
        });

        b.Entity<Check>(e =>
        {
            e.HasKey(c => new { c.UserId, c.HabitId, c.CheckDate });
            e.Property(c => c.UserId).HasMaxLength(UserIdMax);
            e.Property(c => c.HabitId).HasMaxLength(64);
            e.HasOne<Habit>()
                .WithMany()
                .HasForeignKey(c => new { c.UserId, c.HabitId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<UserSettings>(e =>
        {
            e.HasKey(s => s.UserId);
            e.Property(s => s.UserId).HasMaxLength(UserIdMax);
            e.Property(s => s.DataJson).IsRequired();
            e.Property(s => s.TimeZone).HasMaxLength(UserClock.TimeZoneMax);
        });

        // SQL Server compares habit ids case-insensitively by default and the
        // endpoints rely on it, so make SQLite do the same.
        if (Database.IsSqlite())
        {
            b.Entity<Habit>().Property(h => h.Id).UseCollation("NOCASE");
            b.Entity<Check>().Property(c => c.HabitId).UseCollation("NOCASE");
        }
    }
}

/// <summary>
/// The same database on SQLite (the production database on Azure). A separate type only so that
/// its migrations (Migrations/Sqlite) are kept apart from the SQL Server ones (Migrations).
/// </summary>
public sealed class SqliteAppDb(DbContextOptions<SqliteAppDb> opt) : AppDb(opt);
