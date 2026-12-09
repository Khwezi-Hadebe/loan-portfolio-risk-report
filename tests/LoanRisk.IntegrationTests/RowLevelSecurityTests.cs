using Microsoft.Data.SqlClient;

namespace LoanRisk.IntegrationTests;

/// <summary>
/// Runs the report procedures as the demo users (EXECUTE AS USER) to prove the region policy.
/// Fixture regions: Northeast 1001, 1007; West 1002, 1005; South 1003; Midwest 1004.
/// </summary>
public class RowLevelSecurityTests(DatabaseFixture db)
{
    private static readonly string[] NortheastFixtureStates = ["NY", "MA"];

    /// <summary>Runs <paramref name="sql"/> as <paramref name="user"/> and reverts, on one connection.</summary>
    private async Task<List<Dictionary<string, object?>>> AsUserAsync(string user, string sql)
    {
        await using var connection = new SqlConnection(db.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using (var impersonate = new SqlCommand("EXECUTE AS USER = @user;", connection))
        {
            impersonate.Parameters.AddWithValue("@user", user);
            await impersonate.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        try
        {
            return await DatabaseFixture.QueryAsync(connection, sql);
        }
        finally
        {
            await using var revert = new SqlCommand("REVERT;", connection);
            await revert.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }
    }

    private async Task<long> LoansVisibleToAsync(string user)
    {
        var summary = Assert.Single(await AsUserAsync(user, "EXEC rpt.usp_portfolio_summary;"));
        return (long)summary["loans"]!;
    }

    [Theory]
    [InlineData("analyst_northeast", 2)]
    [InlineData("analyst_west", 2)]
    [InlineData("analyst_south", 1)]
    [InlineData("analyst_midwest", 1)]
    [InlineData("head_of_credit", 6)]
    [InlineData("no_access_user", 0)]
    public async Task Each_user_sees_only_their_regions_loans(string user, long expectedLoans)
    {
        db.SkipIfUnavailable();

        Assert.Equal(expectedLoans, await LoansVisibleToAsync(user));
    }

    [Fact]
    public async Task Regional_analyst_region_summary_has_one_row()
    {
        db.SkipIfUnavailable();

        var rows = await AsUserAsync("analyst_west", "EXEC rpt.usp_region_summary;");

        var row = Assert.Single(rows);
        Assert.Equal("W", row["region_code"]);
        Assert.Equal(1.0m, row["default_rate"]);
    }

    [Fact]
    public async Task Policy_also_filters_the_power_bi_extract()
    {
        db.SkipIfUnavailable();

        var rows = await AsUserAsync("analyst_northeast", "EXEC rpt.usp_loan_book_for_bi;");

        Assert.All(rows, r => Assert.Contains((string)r["state_code"]!, NortheastFixtureStates));
        Assert.Equal(2L, rows.Sum(r => (long)r["loans"]!));
    }

    [Fact]
    public async Task Report_users_cannot_read_the_table_directly()
    {
        db.SkipIfUnavailable();

        var ex = await Assert.ThrowsAsync<SqlException>(() => AsUserAsync("analyst_west", "SELECT COUNT(*) AS n FROM dw.loan;"));

        Assert.Equal(229, ex.Number); // permission denied
    }

    [Fact]
    public async Task My_access_reports_the_callers_regions()
    {
        db.SkipIfUnavailable();

        var row = Assert.Single(await AsUserAsync("analyst_south", "EXEC rpt.usp_my_access;"));

        Assert.Equal("analyst_south", row["user_name"]);
        Assert.Equal(false, row["all_regions"]);
        Assert.Equal("S", row["regions"]);
    }

    [Fact]
    public async Task Granting_and_revoking_a_region_changes_what_a_user_sees()
    {
        db.SkipIfUnavailable();

        await db.QueryAsync("EXEC sec.usp_grant_region @principal_name = N'no_access_user', @region_code = 'MW';");
        try
        {
            Assert.Equal(1L, await LoansVisibleToAsync("no_access_user"));
        }
        finally
        {
            await db.QueryAsync("EXEC sec.usp_revoke_region @principal_name = N'no_access_user', @region_code = 'MW';");
        }

        Assert.Equal(0L, await LoansVisibleToAsync("no_access_user"));
    }

    [Fact]
    public async Task Granting_an_unknown_region_is_rejected()
    {
        db.SkipIfUnavailable();

        var ex = await Assert.ThrowsAsync<SqlException>(
            () => db.QueryAsync("EXEC sec.usp_grant_region @principal_name = N'analyst_west', @region_code = 'XX';"));

        Assert.Equal(50301, ex.Number);
    }

    [Fact]
    public async Task Only_the_all_regions_role_can_read_the_power_bi_access_map()
    {
        db.SkipIfUnavailable();

        var ex = await Assert.ThrowsAsync<SqlException>(() => AsUserAsync("analyst_west", "EXEC rpt.usp_user_region_map;"));
        Assert.Equal(50410, ex.Number);

        var map = await AsUserAsync("head_of_credit", "EXEC rpt.usp_user_region_map;");
        Assert.All(map, r => Assert.Contains('@', (string)r["principal_name"]!));
        Assert.Equal(2, map.Count(r => (string)r["principal_name"]! == "central.manager@example.co.za"));
    }

    [Fact]
    public async Task Bi_vintage_curve_is_split_by_region_and_adds_back_up()
    {
        db.SkipIfUnavailable();

        var all = await db.QueryAsync("rpt.usp_vintage_curve_for_bi");
        var west = await AsUserAsync("analyst_west", "EXEC rpt.usp_vintage_curve_for_bi;");

        Assert.Equal(6L, all.Where(r => (short)r["months_on_book"]! == 0).Sum(r => (long)r["loans"]!));
        Assert.All(west, r => Assert.Equal("W", r["region_code"]));

        // 2014 vintage, 36-month: only loan 1002 (West) defaulted, at 13 months on book.
        var at13 = all.Where(r => (byte)r["term_months"]! == 36 && (short)r["vintage_year"]! == 2014 && (short)r["months_on_book"]! == 13);
        Assert.Equal(1L, at13.Sum(r => (long)r["cumulative_defaults"]!));
    }
}
