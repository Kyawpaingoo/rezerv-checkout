using System;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace Infra.Persistence;

// Helpers for MySQL error codes.
internal static class MySqlErrors
{
    // True if the error is a duplicate key on the given index.
    public static bool IsDuplicateKey(DbUpdateException ex, string indexName) => 
        ex.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry } mysql
        && mysql.Message.Contains(indexName, StringComparison.Ordinal);
}
