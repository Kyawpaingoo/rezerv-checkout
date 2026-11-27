using System;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace Infra.Persistence;

internal static class MySqlErrors
{
    public static bool IsDuplicateKey(DbUpdateException ex, string indexName) => 
        ex.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry } mysql
        && mysql.Message.Contains(indexName, StringComparison.Ordinal);
}
