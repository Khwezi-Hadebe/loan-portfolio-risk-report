using LoanRisk.Loader.Data;
using LoanRisk.Loader.Domain;

namespace LoanRisk.Loader.Tests.Data;

public class StagingLoaderTests
{
    private static LoanRecord Loan(int? employmentYears = null, DateOnly? lastPayment = null) => new()
    {
        LoanId = 42,
        LoanAmount = 1000m,
        FundedAmount = 1000m,
        TermMonths = 36,
        InterestRatePct = 9.5m,
        Installment = 32.03m,
        Grade = "B",
        SubGrade = "B2",
        EmploymentYears = employmentYears,
        IssueMonth = new DateOnly(2016, 4, 1),
        LoanStatus = "Current",
        StateCode = "NY",
        TotalReceivedPrincipal = 100m,
        Recoveries = 0m,
        LastPaymentMonth = lastPayment,
        OutstandingPrincipal = 900m,
    };

    [Fact]
    public void Row_values_line_up_with_staging_columns()
    {
        using var table = StagingLoader.CreateTable();

        StagingLoader.AddRow(table, Loan(employmentYears: 4, lastPayment: new DateOnly(2019, 3, 1)));

        var row = table.Rows[0];
        Assert.Equal(42L, row["loan_id"]);
        Assert.Equal((byte)36, row["term_months"]);
        Assert.Equal((byte)4, row["employment_years"]);
        Assert.Equal(new DateTime(2016, 4, 1), row["issue_month"]);
        Assert.Equal(new DateTime(2019, 3, 1), row["last_payment_month"]);
        Assert.Equal(900m, row["outstanding_principal"]);
    }

    [Fact]
    public void Missing_optional_values_become_db_null()
    {
        using var table = StagingLoader.CreateTable();

        StagingLoader.AddRow(table, Loan());

        var row = table.Rows[0];
        Assert.Equal(DBNull.Value, row["employment_years"]);
        Assert.Equal(DBNull.Value, row["annual_income"]);
        Assert.Equal(DBNull.Value, row["last_payment_month"]);
        Assert.Equal(DBNull.Value, row["fico_low"]);
    }

    [Fact]
    public void Staging_columns_match_the_create_table_script()
    {
        var script = File.ReadAllText(Path.Combine(TestPaths.RepositoryRoot, "sql", "deploy", "020_staging.sql"));
        using var table = StagingLoader.CreateTable();

        foreach (System.Data.DataColumn column in table.Columns)
        {
            Assert.Contains($"        {column.ColumnName} ", script, StringComparison.Ordinal);
        }
    }
}
