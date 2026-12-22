using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Infrastructure;

/// <summary>Recognises database rule violations from either SQL Server or SQLite.</summary>
internal static class DbErrors
{
    // SQL Server: 2601 = unique index, 2627 = primary key.
    // SQLite: 1555 = primary key, 2067 = unique index.
    public static bool IsDuplicateKey(DbUpdateException ex) => ex.InnerException
        is SqlException { Number: 2601 or 2627 }
        or SqliteException { SqliteExtendedErrorCode: 1555 or 2067 };

    // SQL Server: 547. SQLite: 787.
    public static bool IsForeignKeyViolation(DbUpdateException ex) => ex.InnerException
        is SqlException { Number: 547 }
        or SqliteException { SqliteExtendedErrorCode: 787 };

    // SQL Server only (2628, legacy 8152). SQLite doesn't enforce column lengths.
    public static bool IsValueTooLong(DbUpdateException ex) => ex.InnerException
        is SqlException { Number: 2628 or 8152 };
}
