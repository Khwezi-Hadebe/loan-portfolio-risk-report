using LoanRisk.Loader.Config;

namespace LoanRisk.Loader.Tests.Config;

public class LoaderSettingsTests
{
    private static LoaderSettings From(Dictionary<string, string> values) =>
        LoaderSettings.FromVariables(name => values.GetValueOrDefault(name));

    [Fact]
    public void Defaults_point_at_the_local_docker_sql_server()
    {
        var settings = From([]);

        Assert.Equal("localhost", settings.SqlHost);
        Assert.Equal(1433, settings.SqlPort);
        Assert.Equal("sa", settings.SqlUser);
        Assert.Equal(LoaderSettings.DefaultDatabase, settings.Database);
        Assert.Equal(0, settings.MaxRows);
        Assert.EndsWith(DatasetSource.FileName, settings.CsvPath, StringComparison.Ordinal);
    }

    [Fact]
    public void Sa_password_from_compose_is_used_when_no_loader_password_is_set()
    {
        var settings = From(new() { ["MSSQL_SA_PASSWORD"] = "Compose#Pass1" });

        Assert.Equal("Compose#Pass1", settings.SqlPassword);
    }

    [Fact]
    public void Loader_password_wins_over_sa_password()
    {
        var settings = From(new() { ["MSSQL_SA_PASSWORD"] = "sa", ["LOANRISK_SQL_PASSWORD"] = "loader" });

        Assert.Equal("loader", settings.SqlPassword);
    }

    [Theory]
    [InlineData("LOANRISK_SQL_PORT", "zero")]
    [InlineData("LOANRISK_SQL_PORT", "0")]
    [InlineData("LOANRISK_MAX_ROWS", "-5")]
    public void Invalid_numbers_fail_with_a_clear_message(string name, string value)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => From(new() { [name] = value }));

        Assert.Contains(name, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Connection_string_requires_a_password()
    {
        var settings = From([]);

        Assert.Throws<InvalidOperationException>(() => settings.ConnectionString());
    }

    [Fact]
    public void Connection_string_targets_the_requested_database()
    {
        var settings = From(new() { ["MSSQL_SA_PASSWORD"] = "x", ["LOANRISK_SQL_PORT"] = "14330" });

        var connectionString = settings.ConnectionString("master");

        Assert.Contains("localhost,14330", connectionString, StringComparison.Ordinal);
        Assert.Contains("Initial Catalog=master", connectionString, StringComparison.Ordinal);
    }

    [Fact]
    public void Describe_never_prints_the_password()
    {
        var settings = From(new() { ["MSSQL_SA_PASSWORD"] = "SuperSecret#1" });

        Assert.DoesNotContain(settings.Describe(), line => line.Contains("SuperSecret", StringComparison.Ordinal));
    }
}
