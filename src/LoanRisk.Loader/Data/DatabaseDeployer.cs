using LoanRisk.Loader.Config;
using Microsoft.Data.SqlClient;

namespace LoanRisk.Loader.Data;

/// <summary>
/// Creates the database if needed, then runs every script in <c>sql/deploy</c> in file-name order.
/// The scripts are idempotent: tables are created only if missing and code uses CREATE OR ALTER,
/// so redeploying after a procedure change does not throw away the loaded data.
/// </summary>
internal sealed class DatabaseDeployer(LoaderSettings settings, TextWriter log)
{
    public async Task DeployAsync(CancellationToken cancellationToken)
    {
        await EnsureDatabaseAsync(cancellationToken);

        await using var connection = new SqlConnection(settings.ConnectionString());
        await connection.OpenAsync(cancellationToken);
        foreach (var path in DeployScripts(settings.SqlDirectory))
        {
            await log.WriteLineAsync($"  running {Path.GetFileName(path)}");
            await SqlScriptRunner.RunFileAsync(connection, path, cancellationToken);
        }
    }

    public static IReadOnlyList<string> DeployScripts(string sqlDirectory)
    {
        var folder = Path.Combine(sqlDirectory, "deploy");
        if (!Directory.Exists(folder))
        {
            throw new DirectoryNotFoundException($"No SQL deploy folder at {Path.GetFullPath(folder)}. Run from the project root.");
        }

        return [.. Directory.GetFiles(folder, "*.sql").Order(StringComparer.Ordinal)];
    }

    private async Task EnsureDatabaseAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(settings.ConnectionString("master"));
        await connection.OpenAsync(cancellationToken);

        // Database names cannot be parameters, so build the statement with QUOTENAME inside SQL.
        const string sql = """
            IF DB_ID(@name) IS NULL
            BEGIN
                DECLARE @create nvarchar(max) = N'CREATE DATABASE ' + QUOTENAME(@name);
                EXEC sys.sp_executesql @create;
            END
            """;
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@name", settings.Database);
        await command.ExecuteNonQueryAsync(cancellationToken);
        await log.WriteLineAsync($"Database {settings.Database} is ready.");
    }
}
