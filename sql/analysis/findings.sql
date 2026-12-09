/*
    findings.sql
    The numbers quoted in the README, produced only by the rpt stored procedures.
    Run with `make findings` (uses sqlcmd inside the SQL Server container, as sa).
*/
SET NOCOUNT ON;

PRINT '== 1. Portfolio summary ==';
EXEC rpt.usp_portfolio_summary;

PRINT '';
PRINT '== 2. Default rate by grade: 36-month loans whose term has ended ==';
EXEC rpt.usp_default_rate_by_grade @term_months = 36, @matured_only = 1;

PRINT '';
PRINT '== 3. Default rate by grade: 60-month loans whose term has ended ==';
EXEC rpt.usp_default_rate_by_grade @term_months = 60, @matured_only = 1;

PRINT '';
PRINT '== 4. Default rate by vintage year: 36-month loans ==';
EXEC rpt.usp_default_rate_by_vintage @term_months = 36, @period = 'year';

PRINT '';
PRINT '== 5. Cumulative default rate at 12, 24 and 36 months on book: 36-month loans ==';
DROP TABLE IF EXISTS #curve;
CREATE TABLE #curve
(
    vintage_year            smallint,
    months_on_book          smallint,
    loans                   bigint,
    cumulative_defaults     bigint,
    cumulative_default_rate decimal(7,4)
);
INSERT #curve EXEC rpt.usp_vintage_curve @term_months = 36, @max_months_on_book = 36;

SELECT
    vintage_year,
    loans          = MAX(loans),
    at_12_months   = MAX(IIF(months_on_book = 12, cumulative_default_rate, NULL)),
    at_24_months   = MAX(IIF(months_on_book = 24, cumulative_default_rate, NULL)),
    at_36_months   = MAX(IIF(months_on_book = 36, cumulative_default_rate, NULL))
FROM #curve
GROUP BY vintage_year
ORDER BY vintage_year;

PRINT '';
PRINT '== 6. Default rate by grade and vintage year (36-month loans, 2012 to 2015 vintages) ==';
DROP TABLE IF EXISTS #matrix;
CREATE TABLE #matrix
(
    grade           char(1),
    vintage_year    smallint,
    loans           bigint,
    defaulted_loans int,
    default_rate    decimal(7,4),
    share_resolved  decimal(7,4)
);
INSERT #matrix EXEC rpt.usp_default_rate_grade_by_vintage @term_months = 36;

SELECT grade, [2012], [2013], [2014], [2015]
FROM (SELECT grade, vintage_year, default_rate FROM #matrix WHERE vintage_year BETWEEN 2012 AND 2015) AS source
PIVOT (MAX(default_rate) FOR vintage_year IN ([2012], [2013], [2014], [2015])) AS pivoted
ORDER BY grade;

PRINT '';
PRINT '== 7. Region summary (all loans; every region because sa is db_owner) ==';
EXEC rpt.usp_region_summary;
