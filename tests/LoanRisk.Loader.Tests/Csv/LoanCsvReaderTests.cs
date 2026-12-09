using LoanRisk.Loader.Csv;

namespace LoanRisk.Loader.Tests.Csv;

public class LoanCsvReaderTests
{
    private static readonly string FixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "loans_sample.csv");

    private static (List<Domain.LoanRecord> Loans, CsvReadStats Stats) ReadFixture(int maxLoans = 0)
    {
        var stats = new CsvReadStats();
        using var reader = new StreamReader(FixturePath);
        var loans = LoanCsvReader.Read(reader, stats, maxLoans).ToList();
        return (loans, stats);
    }

    [Fact]
    public void Reads_good_rows_skips_footers_and_counts_rejects()
    {
        var (loans, stats) = ReadFixture();

        Assert.Equal(6, loans.Count);
        Assert.Equal(6, stats.LoansRead);
        Assert.Equal(2, stats.FooterRows);
        Assert.Equal(1, stats.RejectedRows);
        Assert.Contains("int_rate 'not-a-rate'", Assert.Single(stats.RejectSamples), StringComparison.Ordinal);
    }

    [Fact]
    public void Maps_columns_by_header_name_into_typed_values()
    {
        var (loans, _) = ReadFixture();

        var loan = loans.Single(l => l.LoanId == 1002);
        Assert.Equal(12_000m, loan.FundedAmount);
        Assert.Equal(36, loan.TermMonths);
        Assert.Equal(8.0m, loan.InterestRatePct);
        Assert.Equal("A", loan.Grade);
        Assert.Equal("A4", loan.SubGrade);
        Assert.Equal(3, loan.EmploymentYears);
        Assert.Equal(new DateOnly(2014, 2, 1), loan.IssueMonth);
        Assert.Equal("Charged Off", loan.LoanStatus);
        Assert.Equal("CA", loan.StateCode);
        Assert.Equal(720, loan.FicoLow);
        Assert.Equal(500m, loan.Recoveries);
        Assert.Equal(new DateOnly(2015, 3, 1), loan.LastPaymentMonth);
    }

    [Fact]
    public void Blank_optional_fields_become_null_and_old_percent_format_is_read()
    {
        var (loans, _) = ReadFixture();

        var loan = loans.Single(l => l.LoanId == 1004);
        Assert.Equal(60, loan.TermMonths);
        Assert.Equal(18.25m, loan.InterestRatePct);
        Assert.Null(loan.EmploymentYears);
        Assert.Null(loan.AnnualIncome);
        Assert.Null(loan.DebtToIncome);
        Assert.Null(loan.FicoLow);
        Assert.Null(loan.LastPaymentMonth);
    }

    [Fact]
    public void Quoted_text_with_commas_does_not_shift_columns()
    {
        var (loans, _) = ReadFixture();

        Assert.Equal("car", loans.Single(l => l.LoanId == 1003).Purpose);
    }

    [Fact]
    public void Max_loans_stops_early()
    {
        var (loans, stats) = ReadFixture(maxLoans: 2);

        Assert.Equal([1001L, 1002L], loans.Select(l => l.LoanId));
        Assert.Equal(2, stats.LoansRead);
    }

    [Fact]
    public void Missing_columns_are_reported_by_name()
    {
        using var reader = new StringReader("id,loan_amnt\n1,100\n");

        var ex = Assert.Throws<InvalidDataException>(() => LoanCsvReader.Read(reader, new CsvReadStats()).ToList());

        Assert.Contains("funded_amnt", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Total amount funded in policy code 1: 6417608175", "", true)]
    [InlineData("68407277", "3600.0", false)]
    [InlineData("68407277", "", false)]
    public void Footer_rows_are_recognised(string id, string loanAmount, bool expected) =>
        Assert.Equal(expected, LoanCsvReader.IsFooterRow(id, loanAmount));
}
