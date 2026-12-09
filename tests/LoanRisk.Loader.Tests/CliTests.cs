using LoanRisk.Loader.Config;

namespace LoanRisk.Loader.Tests;

public class CliTests
{
    private static LoaderSettings Settings() =>
        LoaderSettings.FromVariables(name => name == "MSSQL_SA_PASSWORD" ? "Test#Pass1" : null);

    [Fact]
    public async Task Unknown_command_prints_usage_and_returns_2()
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = await Cli.RunAsync(["nope"], Settings, output, error, TestContext.Current.CancellationToken);

        Assert.Equal(2, exitCode);
        Assert.Contains("Unknown command 'nope'", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("config", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Config_command_prints_settings()
    {
        var output = new StringWriter();

        var exitCode = await Cli.RunAsync(["config"], Settings, output, new StringWriter(), TestContext.Current.CancellationToken);

        Assert.Equal(0, exitCode);
        Assert.Contains(LoaderSettings.DefaultDatabase, output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Test#Pass1", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Configuration_errors_return_1_with_a_message()
    {
        var error = new StringWriter();

        var exitCode = await Cli.RunAsync(
            ["config"],
            () => throw new InvalidOperationException("bad setting"),
            new StringWriter(),
            error,
            TestContext.Current.CancellationToken);

        Assert.Equal(1, exitCode);
        Assert.Contains("bad setting", error.ToString(), StringComparison.Ordinal);
    }
}
