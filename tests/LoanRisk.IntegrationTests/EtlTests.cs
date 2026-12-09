using LoanRisk.Loader.Data;
using Microsoft.Data.SqlClient;

namespace LoanRisk.IntegrationTests;

/// <summary>
/// Checks the load and etl.usp_build_loan_book against the fixture loans, whose expected
/// values are worked out by hand in tests/fixtures/README.md.
/// </summary>
public class EtlTests(DatabaseFixture db)
{
    private async Task<Dictionary<string, object?>> LoanAsync(long loanId) =>
        Assert.Single(await db.QueryAsync("SELECT * FROM dw.loan WHERE loan_id = @id", ("@id", loanId)));

    [Fact]
    public async Task Load_stages_good_rows_and_logs_the_counts()
    {
        db.SkipIfUnavailable();

        Assert.Equal(6, db.Load.LoansStaged);
        var log = Assert.Single(await db.QueryAsync("SELECT loans_loaded, footer_rows, rejected_rows FROM etl.load_log"));
        Assert.Equal(6, log["loans_loaded"]);
        Assert.Equal(2, log["footer_rows"]);
        Assert.Equal(1, log["rejected_rows"]);
    }

    [Fact]
    public async Task Build_uses_the_latest_payment_month_as_the_as_of_date()
    {
        db.SkipIfUnavailable();

        Assert.Equal(6, db.Load.Build.Loans);
        Assert.Equal(new DateOnly(2019, 3, 1), db.Load.Build.AsOfMonth);
    }

    [Fact]
    public async Task Charged_off_loan_gets_default_flags_region_and_loss()
    {
        db.SkipIfUnavailable();

        var loan = await LoanAsync(1002);

        Assert.Equal("W", loan["region_code"]);
        Assert.Equal("Defaulted", loan["status_group"]);
        Assert.Equal(true, loan["is_default"]);
        Assert.Equal(true, loan["is_resolved"]);
        Assert.Equal(true, loan["is_matured"]);
        Assert.Equal((short)13, loan["months_on_book_at_last_payment"]);
        Assert.Equal(7_500m, loan["principal_loss"]);
        Assert.Equal("2014-Q1", loan["vintage_quarter"]);
    }

    [Fact]
    public async Task Policy_exception_status_is_mapped_to_its_underlying_outcome()
    {
        db.SkipIfUnavailable();

        var loan = await LoanAsync(1007);

        Assert.Equal("Defaulted", loan["status_group"]);
        Assert.Equal(8_800m, loan["principal_loss"]);
        Assert.Equal("NE", loan["region_code"]);
    }

    [Fact]
    public async Task Loan_without_any_payment_has_zero_months_on_book_and_is_not_matured_yet()
    {
        db.SkipIfUnavailable();

        var loan = await LoanAsync(1004);

        Assert.Equal((short)0, loan["months_on_book_at_last_payment"]);
        Assert.Equal(false, loan["is_matured"]);
        Assert.Equal(true, loan["is_default"]);
    }

    [Fact]
    public async Task Current_loan_is_neither_resolved_nor_defaulted_and_has_no_loss()
    {
        db.SkipIfUnavailable();

        var loan = await LoanAsync(1005);

        Assert.Equal("Performing", loan["status_group"]);
        Assert.Equal(false, loan["is_resolved"]);
        Assert.Equal(0m, loan["principal_loss"]);
    }

    [Fact]
    public async Task Unknown_status_stops_the_build_and_names_the_value()
    {
        db.SkipIfUnavailable();

        await using var connection = new SqlConnection(db.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var transaction = connection.BeginTransaction();
        await using (var insert = new SqlCommand(
            """
            INSERT stg.loan (loan_id, loan_amount, funded_amount, term_months, interest_rate_pct, installment, grade,
                             sub_grade, issue_month, loan_status, state_code, total_received_principal, recoveries,
                             outstanding_principal)
            VALUES (9999, 1, 1, 36, 5, 1, 'A', 'A1', '2018-01-01', 'Restructured', 'NY', 0, 0, 1);
            """,
            connection,
            transaction))
        {
            await insert.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        await using var build = new SqlCommand("EXEC etl.usp_build_loan_book;", connection, transaction);
        var ex = await Assert.ThrowsAsync<SqlException>(() => build.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));

        Assert.Equal(50101, ex.Number);
        Assert.Contains("Restructured", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Redeploying_keeps_the_loaded_data()
    {
        db.SkipIfUnavailable();

        await new DatabaseDeployer(db.Settings, TextWriter.Null).DeployAsync(TestContext.Current.CancellationToken);

        var count = Assert.Single(await db.QueryAsync("SELECT n = COUNT(*) FROM dw.loan"));
        Assert.Equal(6, count["n"]);
    }
}
