using System.Data;
using LoanRisk.Loader.Domain;
using Microsoft.Data.SqlClient;

namespace LoanRisk.Loader.Data;

/// <summary>
/// Replaces the contents of <c>stg.loan</c> with the given loans using SqlBulkCopy,
/// in fixed-size batches so memory use does not grow with the file.
/// </summary>
internal sealed class StagingLoader(string connectionString, TextWriter log, int batchSize = 50_000)
{
    public const string StagingTable = "stg.loan";

    public async Task<int> LoadAsync(IEnumerable<LoanRecord> loans, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var truncate = new SqlCommand($"TRUNCATE TABLE {StagingTable};", connection))
        {
            await truncate.ExecuteNonQueryAsync(cancellationToken);
        }

        using var bulkCopy = new SqlBulkCopy(connection, SqlBulkCopyOptions.TableLock, externalTransaction: null)
        {
            DestinationTableName = StagingTable,
            BatchSize = batchSize,
            BulkCopyTimeout = 0,
        };

        using var table = CreateTable();
        foreach (DataColumn column in table.Columns)
        {
            bulkCopy.ColumnMappings.Add(column.ColumnName, column.ColumnName);
        }

        var total = 0;
        foreach (var loan in loans)
        {
            AddRow(table, loan);
            if (table.Rows.Count == batchSize)
            {
                total += await FlushAsync(bulkCopy, table, cancellationToken);
                await log.WriteLineAsync($"  {total:N0} loans staged");
            }
        }

        total += await FlushAsync(bulkCopy, table, cancellationToken);
        return total;
    }

    /// <summary>An empty table whose column names match <c>stg.loan</c>.</summary>
    public static DataTable CreateTable()
    {
        var table = new DataTable(StagingTable);
        table.Columns.Add("loan_id", typeof(long));
        table.Columns.Add("loan_amount", typeof(decimal));
        table.Columns.Add("funded_amount", typeof(decimal));
        table.Columns.Add("term_months", typeof(byte));
        table.Columns.Add("interest_rate_pct", typeof(decimal));
        table.Columns.Add("installment", typeof(decimal));
        table.Columns.Add("grade", typeof(string));
        table.Columns.Add("sub_grade", typeof(string));
        table.Columns.Add("employment_years", typeof(byte));
        table.Columns.Add("home_ownership", typeof(string));
        table.Columns.Add("annual_income", typeof(decimal));
        table.Columns.Add("verification_status", typeof(string));
        table.Columns.Add("issue_month", typeof(DateTime));
        table.Columns.Add("loan_status", typeof(string));
        table.Columns.Add("purpose", typeof(string));
        table.Columns.Add("state_code", typeof(string));
        table.Columns.Add("debt_to_income", typeof(decimal));
        table.Columns.Add("fico_low", typeof(short));
        table.Columns.Add("total_received_principal", typeof(decimal));
        table.Columns.Add("recoveries", typeof(decimal));
        table.Columns.Add("last_payment_month", typeof(DateTime));
        table.Columns.Add("outstanding_principal", typeof(decimal));
        return table;
    }

    public static void AddRow(DataTable table, LoanRecord loan) =>
        table.Rows.Add(
            loan.LoanId,
            loan.LoanAmount,
            loan.FundedAmount,
            checked((byte)loan.TermMonths),
            loan.InterestRatePct,
            loan.Installment,
            loan.Grade,
            loan.SubGrade,
            loan.EmploymentYears is { } years ? checked((byte)years) : DBNull.Value,
            (object?)loan.HomeOwnership ?? DBNull.Value,
            (object?)loan.AnnualIncome ?? DBNull.Value,
            (object?)loan.VerificationStatus ?? DBNull.Value,
            loan.IssueMonth.ToDateTime(TimeOnly.MinValue),
            loan.LoanStatus,
            (object?)loan.Purpose ?? DBNull.Value,
            loan.StateCode,
            (object?)loan.DebtToIncome ?? DBNull.Value,
            loan.FicoLow is { } fico ? checked((short)fico) : DBNull.Value,
            loan.TotalReceivedPrincipal,
            loan.Recoveries,
            loan.LastPaymentMonth is { } paid ? paid.ToDateTime(TimeOnly.MinValue) : DBNull.Value,
            loan.OutstandingPrincipal);

    private static async Task<int> FlushAsync(SqlBulkCopy bulkCopy, DataTable table, CancellationToken cancellationToken)
    {
        var count = table.Rows.Count;
        if (count > 0)
        {
            await bulkCopy.WriteToServerAsync(table, cancellationToken);
            table.Clear();
        }

        return count;
    }
}
