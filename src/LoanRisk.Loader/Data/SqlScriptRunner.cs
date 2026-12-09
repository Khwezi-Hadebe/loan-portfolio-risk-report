using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace LoanRisk.Loader.Data;

/// <summary>
/// Runs .sql files the way SSMS and sqlcmd do: split on lines that contain only <c>GO</c>,
/// then send each batch separately (CREATE PROCEDURE must be the first statement in a batch).
/// </summary>
internal static partial class SqlScriptRunner
{
    [GeneratedRegex(@"^\s*GO\s*(--.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex GoLine();

    public static IReadOnlyList<string> SplitBatches(string script)
    {
        var batches = new List<string>();
        var current = new StringBuilder();

        foreach (var line in script.ReplaceLineEndings("\n").Split('\n'))
        {
            if (GoLine().IsMatch(line))
            {
                AddIfNotBlank(batches, current);
                current.Clear();
            }
            else
            {
                current.Append(line).Append('\n');
            }
        }

        AddIfNotBlank(batches, current);
        return batches;
    }

    public static async Task RunFileAsync(SqlConnection connection, string path, CancellationToken cancellationToken)
    {
        var script = await File.ReadAllTextAsync(path, cancellationToken);
        await RunScriptAsync(connection, script, Path.GetFileName(path), cancellationToken);
    }

    public static async Task RunScriptAsync(SqlConnection connection, string script, string name, CancellationToken cancellationToken)
    {
        var batches = SplitBatches(script);
        for (var i = 0; i < batches.Count; i++)
        {
            await using var command = new SqlCommand(batches[i], connection) { CommandTimeout = 0 };
            try
            {
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException($"{name}, batch {i + 1} of {batches.Count}: {ex.Message}", ex);
            }
        }
    }

    private static void AddIfNotBlank(List<string> batches, StringBuilder batch)
    {
        var text = batch.ToString();
        if (!string.IsNullOrWhiteSpace(text))
        {
            batches.Add(text);
        }
    }
}
