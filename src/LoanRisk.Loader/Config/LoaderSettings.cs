using Microsoft.Data.SqlClient;

namespace LoanRisk.Loader.Config;

/// <summary>
/// Everything the loader needs to know about its environment. Values come from
/// environment variables (optionally via a <c>.env</c> file) with safe local defaults.
/// </summary>
internal sealed record LoaderSettings
{
    public const string DefaultDatabase = "loan_portfolio_risk_report";

    public required string SqlHost { get; init; }
    public required int SqlPort { get; init; }
    public required string SqlUser { get; init; }
    public required string SqlPassword { get; init; }
    public required string Database { get; init; }
    public required string DataDirectory { get; init; }
    public required string SqlDirectory { get; init; }

    /// <summary>Stop after this many CSV rows (0 loads everything). Handy for a quick first run.</summary>
    public required int MaxRows { get; init; }

    public string CsvPath => Path.Combine(DataDirectory, DatasetSource.FileName);

    /// <summary>Builds settings from a variable lookup, so tests can pass a dictionary.</summary>
    public static LoaderSettings FromVariables(Func<string, string?> lookup)
    {
        string Get(string name, string fallback) =>
            string.IsNullOrWhiteSpace(lookup(name)) ? fallback : lookup(name)!.Trim();

        var password = Get("LOANRISK_SQL_PASSWORD", Get("MSSQL_SA_PASSWORD", ""));

        return new LoaderSettings
        {
            SqlHost = Get("LOANRISK_SQL_HOST", "localhost"),
            SqlPort = ParsePositiveInt(Get("LOANRISK_SQL_PORT", "1433"), "LOANRISK_SQL_PORT"),
            SqlUser = Get("LOANRISK_SQL_USER", "sa"),
            SqlPassword = password,
            Database = Get("LOANRISK_DATABASE", DefaultDatabase),
            DataDirectory = Get("LOANRISK_DATA_DIR", Path.Combine("data", "raw")),
            SqlDirectory = Get("LOANRISK_SQL_DIR", "sql"),
            MaxRows = ParseNonNegativeInt(Get("LOANRISK_MAX_ROWS", "0"), "LOANRISK_MAX_ROWS"),
        };
    }

    public static LoaderSettings FromEnvironment() => FromVariables(Environment.GetEnvironmentVariable);

    /// <summary>Connection string for <paramref name="database"/> (defaults to the project database).</summary>
    public string ConnectionString(string? database = null)
    {
        if (string.IsNullOrEmpty(SqlPassword))
        {
            throw new InvalidOperationException(
                "No SQL Server password set. Copy .env.example to .env and set MSSQL_SA_PASSWORD.");
        }

        var builder = new SqlConnectionStringBuilder
        {
            DataSource = $"{SqlHost},{SqlPort}",
            InitialCatalog = database ?? Database,
            UserID = SqlUser,
            Password = SqlPassword,
            // The Docker image uses a self-signed certificate; fine for a local dev box only.
            TrustServerCertificate = true,
            ApplicationName = "loanrisk-loader",
            ConnectTimeout = 15,
        };
        return builder.ConnectionString;
    }

    /// <summary>Settings as display lines with the password masked.</summary>
    public IEnumerable<string> Describe()
    {
        yield return $"SQL Server : {SqlHost},{SqlPort} as {SqlUser}";
        yield return $"Password   : {(string.IsNullOrEmpty(SqlPassword) ? "(not set)" : "********")}";
        yield return $"Database   : {Database}";
        yield return $"CSV file   : {CsvPath}";
        yield return $"SQL folder : {SqlDirectory}";
        yield return $"Max rows   : {(MaxRows == 0 ? "all" : MaxRows.ToString(System.Globalization.CultureInfo.InvariantCulture))}";
    }

    private static int ParsePositiveInt(string value, string name) =>
        int.TryParse(value, out var n) && n > 0
            ? n
            : throw new InvalidOperationException($"{name} must be a positive whole number, got '{value}'.");

    private static int ParseNonNegativeInt(string value, string name) =>
        int.TryParse(value, out var n) && n >= 0
            ? n
            : throw new InvalidOperationException($"{name} must be zero or a positive whole number, got '{value}'.");
}
