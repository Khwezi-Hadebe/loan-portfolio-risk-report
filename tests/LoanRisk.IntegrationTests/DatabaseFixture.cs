using System.Data;
using LoanRisk.Loader;
using LoanRisk.Loader.Config;
using LoanRisk.Loader.Data;
using Microsoft.Data.SqlClient;

[assembly: AssemblyFixture(typeof(LoanRisk.IntegrationTests.DatabaseFixture))]

namespace LoanRisk.IntegrationTests;

/// <summary>
/// Creates a throwaway database, deploys every script in sql/deploy into it and loads the
/// seven-row fixture CSV through the real loader. Shared by all integration tests.
/// If SQL Server isn't reachable the tests are skipped with the reason, not failed.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    public const string TestDatabase = "loan_portfolio_risk_report_test";

    internal LoaderSettings Settings { get; private set; } = null!;
    internal LoadResult Load { get; private set; } = null!;
    public string? SkipReason { get; private set; }

    public string ConnectionString => Settings.ConnectionString();

    public async ValueTask InitializeAsync()
    {
        var root = FindRepositoryRoot();
        DotEnv.LoadIfPresent(Path.Combine(root, ".env"));
        var configured = LoaderSettings.FromEnvironment();
        Settings = configured with { Database = TestDatabase, SqlDirectory = Path.Combine(root, "sql") };

        if (string.IsNullOrEmpty(Settings.SqlPassword))
        {
            SkipReason = "MSSQL_SA_PASSWORD is not set (copy .env.example to .env and run `make up`).";
            return;
        }

        try
        {
            await SqlServer.GetVersionAsync(Settings.ConnectionString("master"), CancellationToken.None);
        }
        catch (SqlException ex)
        {
            SkipReason = $"SQL Server is not reachable at {Settings.SqlHost},{Settings.SqlPort} ({ex.Message}). Run `make up`.";
            return;
        }

        await DropDatabaseAsync();
        await new DatabaseDeployer(Settings, TextWriter.Null).DeployAsync(CancellationToken.None);

        var csv = Path.Combine(AppContext.BaseDirectory, "Fixtures", "loans_sample.csv");
        Load = await new LoadWorkflow(ConnectionString, TextWriter.Null).RunAsync(csv, maxLoans: 0, CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        if (SkipReason is null)
        {
            await DropDatabaseAsync();
        }
    }

    /// <summary>
    /// Skips the calling test when SQL Server isn't available. In CI, LOANRISK_REQUIRE_SQL=1
    /// turns that into a failure, so a broken database service can't pass as "all skipped".
    /// </summary>
    public void SkipIfUnavailable()
    {
        if (SkipReason is not null && Environment.GetEnvironmentVariable("LOANRISK_REQUIRE_SQL") == "1")
        {
            Assert.Fail($"LOANRISK_REQUIRE_SQL=1 but: {SkipReason}");
        }

        Assert.SkipWhen(SkipReason is not null, SkipReason ?? "");
    }

    /// <summary>Runs a stored procedure (or any SQL batch) and returns its first result set.</summary>
    public async Task<List<Dictionary<string, object?>>> QueryAsync(
        string commandText, params (string Name, object Value)[] parameters)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        return await QueryAsync(connection, commandText, parameters);
    }

    public static async Task<List<Dictionary<string, object?>>> QueryAsync(
        SqlConnection connection, string commandText, params (string Name, object Value)[] parameters)
    {
        await using var command = new SqlCommand(commandText, connection)
        {
            CommandType = commandText.Contains(' ', StringComparison.Ordinal) ? CommandType.Text : CommandType.StoredProcedure,
        };
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var rows = new List<Dictionary<string, object?>>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < reader.FieldCount; i++)
            {
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            }

            rows.Add(row);
        }

        return rows;
    }

    private async Task DropDatabaseAsync()
    {
        SqlConnection.ClearAllPools();
        await using var connection = new SqlConnection(Settings.ConnectionString("master"));
        await connection.OpenAsync();
        const string sql = """
            IF DB_ID(@name) IS NOT NULL
            BEGIN
                DECLARE @drop nvarchar(max) =
                    N'ALTER DATABASE ' + QUOTENAME(@name) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; ' +
                    N'DROP DATABASE ' + QUOTENAME(@name) + N';';
                EXEC sys.sp_executesql @drop;
            END
            """;
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@name", TestDatabase);
        await command.ExecuteNonQueryAsync();
    }

    private static string FindRepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "LoanRisk.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Could not find LoanRisk.slnx above the test output folder.");
    }
}
