using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FlooringManager.Infrastructure.Common;

internal static class DbErrors
{
    /// <summary>
    /// True when a save failed on a unique index, on Postgres or on the SQLite provider
    /// the integration tests use. SQLite is matched by name so this project does not
    /// need to reference its package.
    /// </summary>
    public static bool IsUniqueViolation(DbUpdateException exception)
    {
        for (var inner = exception.InnerException; inner is not null; inner = inner.InnerException)
        {
            if (inner is PostgresException postgres
                && postgres.SqlState == PostgresErrorCodes.UniqueViolation)
                return true;

            if (string.Equals(
                    inner.GetType().FullName,
                    "Microsoft.Data.Sqlite.SqliteException",
                    StringComparison.Ordinal)
                && inner.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
