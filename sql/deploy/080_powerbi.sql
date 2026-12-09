/*
    080_powerbi.sql
    Extra procedures shaped for the Power BI semantic model (see docs/powerbi/).
    Power BI imports with one service login that sees every region, then applies its own
    region role, so every table it imports must carry region_code. That is why the vintage
    curve has a separate BI version split by region, with additive columns only.
*/

CREATE OR ALTER PROCEDURE rpt.usp_dim_region
AS
BEGIN
    SET NOCOUNT ON;

    SELECT region_code, region_name FROM ref.region ORDER BY region_name;
END;
GO

/*
    Cumulative defaults by vintage, term, region and months on book. Loans and
    cumulative_defaults add up across regions, so the report computes
    rate = SUM(cumulative_defaults) / SUM(loans) for whatever regions the viewer may see.
    Each vintage stops at the age of its youngest loan, taken across all regions so every
    region's curve has the same length.
*/
CREATE OR ALTER PROCEDURE rpt.usp_vintage_curve_for_bi
    @max_months_on_book smallint = 60
AS
BEGIN
    SET NOCOUNT ON;

    IF @max_months_on_book NOT BETWEEN 1 AND 120
        THROW 50400, N'@max_months_on_book must be between 1 and 120.', 1;

    DECLARE @as_of_month date = (SELECT as_of_month FROM dw.portfolio_snapshot);

    WITH vintage AS
    (
        SELECT
            l.term_months,
            l.vintage_year,
            observed_months = MIN(DATEDIFF(MONTH, l.issue_month, @as_of_month))
        FROM dw.loan AS l
        GROUP BY l.term_months, l.vintage_year
    ),
    vintage_region AS
    (
        SELECT l.term_months, l.vintage_year, l.region_code, loans = COUNT_BIG(*)
        FROM dw.loan AS l
        GROUP BY l.term_months, l.vintage_year, l.region_code
    ),
    defaults_by_month AS
    (
        SELECT l.term_months, l.vintage_year, l.region_code,
               months_on_book = l.months_on_book_at_last_payment, defaults = COUNT_BIG(*)
        FROM dw.loan AS l
        WHERE l.is_default = 1
        GROUP BY l.term_months, l.vintage_year, l.region_code, l.months_on_book_at_last_payment
    ),
    curve AS
    (
        SELECT
            vr.term_months,
            vr.vintage_year,
            vr.region_code,
            months_on_book = CAST(m.value AS smallint),
            vr.loans,
            v.observed_months,
            cumulative_defaults = SUM(COALESCE(d.defaults, 0)) OVER (
                PARTITION BY vr.term_months, vr.vintage_year, vr.region_code
                ORDER BY m.value ROWS UNBOUNDED PRECEDING)
        FROM vintage_region AS vr
        JOIN vintage AS v
            ON v.term_months = vr.term_months AND v.vintage_year = vr.vintage_year
        CROSS JOIN GENERATE_SERIES(0, CAST(@max_months_on_book AS int)) AS m
        LEFT JOIN defaults_by_month AS d
            ON  d.term_months = vr.term_months
            AND d.vintage_year = vr.vintage_year
            AND d.region_code = vr.region_code
            AND d.months_on_book = m.value
    )
    SELECT term_months, vintage_year, region_code, months_on_book, loans, cumulative_defaults
    FROM curve
    WHERE months_on_book <= observed_months
    ORDER BY term_months, vintage_year, region_code, months_on_book;
END;
GO

-- UPN to region map for the Power BI "Regional analyst" role. Database user names are left out.
CREATE OR ALTER PROCEDURE rpt.usp_user_region_map
AS
BEGIN
    SET NOCOUNT ON;

    IF IS_MEMBER(N'db_owner') = 0 AND IS_MEMBER(N'risk_all_regions') = 0
        THROW 50410, N'Only the Power BI service account (risk_all_regions) may read the access map.', 1;

    SELECT principal_name = LOWER(principal_name), region_code
    FROM sec.region_access
    WHERE principal_name LIKE N'%_@_%'
    ORDER BY principal_name, region_code;
END;
GO
