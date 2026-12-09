using System.Data;
using LoanRisk.Loader.Csv;
using Microsoft.Data.SqlClient;

namespace LoanRisk.Loader;

/// <summary>What a load did, for the console summary and the tests.</summary>
internal sealed record LoadResult(int LoansStaged, CsvReadStats Stats);

/// <summary>
/// The "load" command: CSV -> stg.loan (bulk copy) -> etl.load_log.
/// Kept separate from the CLI so the integration tests can run it against a fixture file.
/// </summary>
internal sealed class LoadWorkflow(string connectionString, TextWriter log)
{
    public async Task<LoadResult> RunAsync(string csvPath, int maxLoans, CancellationToken cancellationToken)
    {
        if (!File.Exists(csvPath))
        {
            throw new FileNotFoundException($"{csvPath} not found. Run `make download` first.", csvPath);
        }

        await log.WriteLineAsync($"Reading {csvPath}{(maxLoans > 0 ? $" (first {maxLoans:N0} loans)" : "")}");
        var stats = new CsvReadStats();
        int staged;
        using (var reader = new StreamReader(csvPath))
        {
            var loans = LoanCsvReader.Read(reader, stats, maxLoans);
            staged = await new Data.StagingLoader(connectionString, log).LoadAsync(loans, cancellationToken);
        }

        await RecordLoadAsync(Path.GetFileName(csvPath), stats, cancellationToken);
        await WriteSummaryAsync(staged, stats);
        return new LoadResult(staged, stats);
    }

    private async Task RecordLoadAsync(string sourceFile, CsvReadStats stats, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("etl.usp_record_load", connection) { CommandType = CommandType.StoredProcedure };
        command.Parameters.AddWithValue("@source_file", sourceFile);
        command.Parameters.AddWithValue("@loans_loaded", stats.LoansRead);
        command.Parameters.AddWithValue("@footer_rows", stats.FooterRows);
        command.Parameters.AddWithValue("@rejected_rows", stats.RejectedRows);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task WriteSummaryAsync(int staged, CsvReadStats stats)
    {
        await log.WriteLineAsync($"Staged {staged:N0} loans into stg.loan.");
        await log.WriteLineAsync($"Skipped {stats.FooterRows:N0} summary footer rows and rejected {stats.RejectedRows:N0} rows.");
        foreach (var sample in stats.RejectSamples)
        {
            await log.WriteLineAsync($"  rejected {sample}");
        }
    }
}
