using Microsoft.Data.SqlClient;

namespace LoanRisk.Loader.Data;

/// <summary>Small helpers for talking to SQL Server.</summary>
internal static class SqlServer
{
    public static async Task<string> GetVersionAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            "SELECT CONCAT(CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(32)), N' ', CAST(SERVERPROPERTY('Edition') AS nvarchar(64)))",
            connection);
        return (string)(await command.ExecuteScalarAsync(cancellationToken))!;
    }
}
