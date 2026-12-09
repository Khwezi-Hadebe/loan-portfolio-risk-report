using LoanRisk.Loader.Data;

namespace LoanRisk.Loader.Tests.Data;

public class SqlScriptRunnerTests
{
    [Fact]
    public void Splits_on_go_lines_only()
    {
        const string script = """
            CREATE TABLE t (category varchar(10));
            GO
            CREATE OR ALTER PROCEDURE p AS SELECT 'GO' AS word;
            go -- trailing comment
              GO
            SELECT 1;
            """;

        var batches = SqlScriptRunner.SplitBatches(script);

        Assert.Equal(3, batches.Count);
        Assert.Contains("CREATE TABLE t", batches[0], StringComparison.Ordinal);
        Assert.Contains("SELECT 'GO' AS word", batches[1], StringComparison.Ordinal);
        Assert.Equal("SELECT 1;", batches[2].Trim());
    }

    [Fact]
    public void Handles_windows_line_endings() =>
        Assert.Equal(2, SqlScriptRunner.SplitBatches("SELECT 1;\r\nGO\r\nSELECT 2;\r\n").Count);

    [Fact]
    public void Blank_script_has_no_batches() =>
        Assert.Empty(SqlScriptRunner.SplitBatches("\nGO\n  \nGO\n"));

    [Fact]
    public void Deploy_scripts_run_in_file_name_order()
    {
        var root = Directory.CreateTempSubdirectory("loanrisk-sql-");
        try
        {
            var deploy = Directory.CreateDirectory(Path.Combine(root.FullName, "deploy"));
            foreach (var name in new[] { "020_b.sql", "010_a.sql", "100_c.sql", "notes.txt" })
            {
                File.WriteAllText(Path.Combine(deploy.FullName, name), "SELECT 1;");
            }

            var scripts = DatabaseDeployer.DeployScripts(root.FullName).Select(Path.GetFileName);

            Assert.Equal(["010_a.sql", "020_b.sql", "100_c.sql"], scripts);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void Real_deploy_scripts_exist_and_split_cleanly()
    {
        var sqlDirectory = Path.Combine(TestPaths.RepositoryRoot, "sql");

        var scripts = DatabaseDeployer.DeployScripts(sqlDirectory);

        Assert.NotEmpty(scripts);
        Assert.All(scripts, path => Assert.NotEmpty(SqlScriptRunner.SplitBatches(File.ReadAllText(path))));
    }
}
