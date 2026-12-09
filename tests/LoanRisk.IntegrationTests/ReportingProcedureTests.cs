using Microsoft.Data.SqlClient;

namespace LoanRisk.IntegrationTests;

/// <summary>
/// Calls the rpt procedures as the dbo user (who sees every region) and checks the
/// numbers against values worked out by hand from the six fixture loans.
/// </summary>
public class ReportingProcedureTests(DatabaseFixture db)
{
    [Fact]
    public async Task Portfolio_summary_adds_up()
    {
        db.SkipIfUnavailable();

        var row = Assert.Single(await db.QueryAsync("rpt.usp_portfolio_summary"));

        Assert.Equal(6L, row["loans"]);
        Assert.Equal(70_000m, row["funded_amount"]);
        Assert.Equal(5, row["resolved_loans"]);
        Assert.Equal(3, row["defaulted_loans"]);
        Assert.Equal(0.6m, row["default_rate"]);
        Assert.Equal(33_800m, row["principal_loss"]);
        Assert.Equal(0.52m, row["loss_rate"]);
    }

    [Fact]
    public async Task Default_rate_by_grade_uses_matured_36_month_loans()
    {
        db.SkipIfUnavailable();

        var rows = await db.QueryAsync("rpt.usp_default_rate_by_grade", ("@term_months", 36));

        Assert.Equal(["A", "B", "C"], rows.Select(r => (string)r["grade"]!));
        var gradeA = rows[0];
        Assert.Equal(2L, gradeA["loans"]);
        Assert.Equal(1, gradeA["defaulted_loans"]);
        Assert.Equal(0.5m, gradeA["default_rate"]);
        Assert.Equal(0m, rows[2]["default_rate"]);
    }

    [Fact]
    public async Task Default_rate_leaves_unresolved_loans_out_of_the_denominator()
    {
        db.SkipIfUnavailable();

        var rows = await db.QueryAsync("rpt.usp_default_rate_by_grade", ("@matured_only", false));

        var gradeB = rows.Single(r => (string)r["grade"]! == "B");
        Assert.Equal(2L, gradeB["loans"]);
        Assert.Equal(1.0m, gradeB["default_rate"]);
        Assert.Equal(0.5m, gradeB["share_resolved"]);
    }

    [Fact]
    public async Task Sub_grade_option_splits_grades()
    {
        db.SkipIfUnavailable();

        var rows = await db.QueryAsync("rpt.usp_default_rate_by_grade", ("@matured_only", false), ("@by_sub_grade", true));

        Assert.Equal(["A3", "A4", "B4", "B5", "C2", "D1"], rows.Select(r => (string)r["grade"]!));
    }

    [Fact]
    public async Task Vintage_report_groups_36_month_loans_by_issue_year()
    {
        db.SkipIfUnavailable();

        var rows = await db.QueryAsync("rpt.usp_default_rate_by_vintage", ("@term_months", 36));

        Assert.Equal(["2010", "2014", "2017"], rows.Select(r => (string)r["vintage"]!));
        var v2014 = rows[1];
        Assert.Equal(3L, v2014["loans"]);
        Assert.Equal(0.3333m, v2014["default_rate"]);
        Assert.Equal(true, v2014["fully_matured"]);
        var v2017 = rows[2];
        Assert.Null(v2017["default_rate"]);
        Assert.Equal(false, v2017["fully_matured"]);
    }

    [Fact]
    public async Task Vintage_report_by_quarter_and_grade()
    {
        db.SkipIfUnavailable();

        var rows = await db.QueryAsync(
            "rpt.usp_default_rate_by_vintage", ("@term_months", 36), ("@grade", "A"), ("@period", "quarter"));

        var row = Assert.Single(rows);
        Assert.Equal("2014-Q1", row["vintage"]);
        Assert.Equal(2L, row["loans"]);
    }

    [Fact]
    public async Task Vintage_curve_steps_up_in_the_month_of_default_and_stops_at_the_observed_age()
    {
        db.SkipIfUnavailable();

        var rows = await db.QueryAsync("rpt.usp_vintage_curve", ("@term_months", 36));

        var v2014 = rows.Where(r => (short)r["vintage_year"]! == 2014).ToList();
        Assert.Equal(0m, v2014.Single(r => (short)r["months_on_book"]! == 12)["cumulative_default_rate"]);
        Assert.Equal(0.3333m, v2014.Single(r => (short)r["months_on_book"]! == 13)["cumulative_default_rate"]);
        Assert.Equal(60, v2014.Max(r => (short)r["months_on_book"]!));

        // The 2017 loan was issued in December 2017; by March 2019 it is 15 months old.
        Assert.Equal(15, rows.Where(r => (short)r["vintage_year"]! == 2017).Max(r => (short)r["months_on_book"]!));
    }

    [Fact]
    public async Task Region_summary_maps_states_to_census_regions()
    {
        db.SkipIfUnavailable();

        var rows = await db.QueryAsync("rpt.usp_region_summary");

        var byRegion = rows.ToDictionary(r => (string)r["region_code"]!, r => (long)r["loans"]!);
        Assert.Equal(new Dictionary<string, long> { ["MW"] = 1, ["NE"] = 2, ["S"] = 1, ["W"] = 2 }, byRegion);
    }

    [Fact]
    public async Task Power_bi_extract_keeps_every_loan_and_default()
    {
        db.SkipIfUnavailable();

        var rows = await db.QueryAsync("rpt.usp_loan_book_for_bi");

        Assert.Equal(6L, rows.Sum(r => (long)r["loans"]!));
        Assert.Equal(3, rows.Sum(r => (int)r["defaulted_loans"]!));
        Assert.Equal(33_800m, rows.Sum(r => (decimal)r["principal_loss"]!));
    }

    [Theory]
    [InlineData("rpt.usp_default_rate_by_grade", "@term_months", 48, 50200)]
    [InlineData("rpt.usp_default_rate_by_vintage", "@period", "month", 50211)]
    [InlineData("rpt.usp_default_rate_by_vintage", "@grade", "Z", 50212)]
    [InlineData("rpt.usp_vintage_curve", "@max_months_on_book", 0, 50231)]
    public async Task Bad_parameters_are_rejected_with_a_clear_error(string procedure, string parameter, object value, int errorNumber)
    {
        db.SkipIfUnavailable();

        var ex = await Assert.ThrowsAsync<SqlException>(() => db.QueryAsync(procedure, (parameter, value)));

        Assert.Equal(errorNumber, ex.Number);
    }
}
