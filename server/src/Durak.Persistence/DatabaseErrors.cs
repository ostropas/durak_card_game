using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Durak.Persistence;

internal static class DatabaseErrors
{
    public static bool IsDuplicate(this DbUpdateException exception)
    {
        return exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
    }
}
