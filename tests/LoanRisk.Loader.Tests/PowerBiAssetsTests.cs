using System.Text.Json;
using System.Text.RegularExpressions;

namespace LoanRisk.Loader.Tests;

/// <summary>
/// The Power BI files can't be opened in CI, so these tests check what can be checked
/// statically: they parse, and they only call stored procedures that the deploy scripts create.
/// </summary>
public partial class PowerBiAssetsTests
{
    private static readonly string PowerBiFolder = Path.Combine(TestPaths.RepositoryRoot, "docs", "powerbi");

    [GeneratedRegex(@"EXEC\s+(rpt\.usp_\w+)", RegexOptions.IgnoreCase)]
    private static partial Regex ExecCall();

    [GeneratedRegex(@"CREATE\s+OR\s+ALTER\s+PROCEDURE\s+(\w+\.\w+)", RegexOptions.IgnoreCase)]
    private static partial Regex ProcedureDefinition();

    [GeneratedRegex("#[0-9A-Fa-f]{6}")]
    private static partial Regex HexColour();

    private static HashSet<string> DeployedProcedures() =>
        Directory.GetFiles(Path.Combine(TestPaths.RepositoryRoot, "sql", "deploy"), "*.sql")
            .SelectMany(path => ProcedureDefinition().Matches(File.ReadAllText(path)))
            .Select(match => match.Groups[1].Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Every_power_query_calls_a_procedure_that_exists()
    {
        var procedures = DeployedProcedures();
        var queries = Directory.GetFiles(Path.Combine(PowerBiFolder, "power-query"), "*.pq")
            .Where(path => !Path.GetFileName(path).StartsWith("00_", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(queries);
        foreach (var query in queries)
        {
            var calls = ExecCall().Matches(File.ReadAllText(query)).Select(m => m.Groups[1].Value).ToList();
            Assert.True(calls.Count == 1, $"{Path.GetFileName(query)} should call exactly one rpt procedure.");
            Assert.True(procedures.Contains(calls[0]), $"{Path.GetFileName(query)} calls {calls[0]}, which no deploy script creates.");
        }
    }

    [Fact]
    public void Theme_is_valid_json_with_the_three_palette_colours()
    {
        var json = File.ReadAllText(Path.Combine(PowerBiFolder, "theme", "loan-risk-theme.json"));

        using var theme = JsonDocument.Parse(json);

        Assert.Equal(8, theme.RootElement.GetProperty("dataColors").GetArrayLength());
        Assert.Equal("#13294B", theme.RootElement.GetProperty("foreground").GetString()); // navy
        Assert.Equal("#F26B1D", theme.RootElement.GetProperty("bad").GetString());        // orange
        Assert.Equal("#F8F1E4", theme.RootElement.GetProperty("visualStyles").GetProperty("page").GetProperty("*")
            .GetProperty("background")[0].GetProperty("color").GetProperty("solid").GetProperty("color").GetString()); // cream
    }

    [Fact]
    public void Dax_files_do_not_hard_code_colours()
    {
        // The theme file is the single place for palette values.
        foreach (var path in Directory.GetFiles(PowerBiFolder, "*.dax"))
        {
            Assert.False(HexColour().IsMatch(File.ReadAllText(path)), $"{Path.GetFileName(path)} contains a hex colour.");
        }
    }
}
