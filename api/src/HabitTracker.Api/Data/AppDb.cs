using HabitTracker.Api.Domain;
using HabitTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Data;

// Users live in Auth0 — we only keep per-user data here, keyed by the Auth0
// subject claim (sub) stored as UserId.
public class AppDb(DbContextOptions<AppDb> opt) : DbContext(opt)
{
    public DbSet<Habit> Habits => Set<Habit>();
    public DbSet<Check> Checks => Set<Check>();
    public DbSet<UserSettings> Settings => Set<UserSettings>();

    // Auth0 sub claims are bounded in practice (e.g. "auth0|<24-hex>", "google-oauth2|<numeric>").
    // 128 covers all documented provider prefixes with room to spare.
    private const int UserIdMax = 128;

    protected override void OnModelCreating(ModelBuilder b)
    {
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
