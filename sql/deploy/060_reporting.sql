/*
    060_reporting.sql
    The rpt schema is the only thing report users are given access to (EXECUTE on rpt).
    Every procedure reads dw.loan, so the row-level security policy on that table
    decides which regions' loans each caller sees.

    Definitions used throughout:
      default rate  = defaulted loans / resolved loans (paid off or defaulted).
                      Loans still running are left out, because their outcome is unknown.
      share resolved = resolved loans / all loans. Below about 0.95 the default rate
                      for that group is still moving and should be read with care.
      loss rate     = principal lost on defaulted loans / principal funded on resolved loans.
*/

CREATE OR ALTER PROCEDURE rpt.usp_portfolio_summary
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        as_of_month            = (SELECT as_of_month FROM dw.portfolio_snapshot),
        loans                  = COUNT_BIG(*),
        funded_amount          = SUM(l.funded_amount),
        avg_interest_rate_pct  = CAST(SUM(l.interest_rate_pct * l.funded_amount) / NULLIF(SUM(l.funded_amount), 0) AS decimal(5,2)),
        resolved_loans         = SUM(CAST(l.is_resolved AS int)),
        defaulted_loans        = SUM(CAST(l.is_default AS int)),
        default_rate           = CAST(SUM(CAST(l.is_default AS int)) * 1.0 / NULLIF(SUM(CAST(l.is_resolved AS int)), 0) AS decimal(7,4)),
        principal_loss         = SUM(l.principal_loss),
        loss_rate              = CAST(SUM(l.principal_loss) / NULLIF(SUM(IIF(l.is_resolved = 1, l.funded_amount, 0)), 0) AS decimal(7,4)),
        late_31_120_loans      = SUM(IIF(l.status_group = 'Late 31-120', 1, 0)),
        outstanding_principal  = SUM(l.outstanding_principal)
    FROM dw.loan AS l;
END;
GO

CREATE OR ALTER PROCEDURE rpt.usp_default_rate_by_grade
    @term_months   tinyint = NULL,  -- 36, 60 or NULL for both
    @matured_only  bit     = 1,     -- 1 = only loans whose full term has passed
    @by_sub_grade  bit     = 0      -- 1 = A1 to G5 instead of A to G
AS
/* varchar on both IIF branches: mixing char(1) and char(2) would pad "A" to "A ". */
BEGIN
    SET NOCOUNT ON;

    IF @term_months IS NOT NULL AND @term_months NOT IN (36, 60)
        THROW 50200, N'@term_months must be 36, 60 or NULL.', 1;

    SELECT
        grade                  = IIF(@by_sub_grade = 1, CAST(l.sub_grade AS varchar(2)), CAST(l.grade AS varchar(2))),
        loans                  = COUNT_BIG(*),
        resolved_loans         = SUM(CAST(l.is_resolved AS int)),
        defaulted_loans        = SUM(CAST(l.is_default AS int)),
        default_rate           = CAST(SUM(CAST(l.is_default AS int)) * 1.0 / NULLIF(SUM(CAST(l.is_resolved AS int)), 0) AS decimal(7,4)),
        share_resolved         = CAST(SUM(CAST(l.is_resolved AS int)) * 1.0 / COUNT_BIG(*) AS decimal(7,4)),
        avg_interest_rate_pct  = CAST(AVG(l.interest_rate_pct) AS decimal(5,2)),
        loss_rate              = CAST(SUM(l.principal_loss) / NULLIF(SUM(IIF(l.is_resolved = 1, l.funded_amount, 0)), 0) AS decimal(7,4))
    FROM dw.loan AS l
    WHERE (@term_months IS NULL OR l.term_months = @term_months)
      AND (@matured_only = 0 OR l.is_matured = 1)
    GROUP BY IIF(@by_sub_grade = 1, CAST(l.sub_grade AS varchar(2)), CAST(l.grade AS varchar(2)))
    ORDER BY grade;
END;
GO

CREATE OR ALTER PROCEDURE rpt.usp_default_rate_by_vintage
    @term_months tinyint    = 36,      -- 36 or 60; mixing terms blurs vintages
    @grade       char(1)    = NULL,    -- A to G, or NULL for all grades
    @period      varchar(7) = 'year'   -- 'year' or 'quarter'
AS
BEGIN
    SET NOCOUNT ON;

    IF @term_months NOT IN (36, 60)
        THROW 50210, N'@term_months must be 36 or 60.', 1;
    IF @period NOT IN ('year', 'quarter')
        THROW 50211, N'@period must be ''year'' or ''quarter''.', 1;
    IF @grade IS NOT NULL AND @grade NOT BETWEEN 'A' AND 'G'
        THROW 50212, N'@grade must be a letter from A to G, or NULL.', 1;

    SELECT
        vintage                = IIF(@period = 'year', CAST(l.vintage_year AS varchar(7)), CAST(l.vintage_quarter AS varchar(7))),
        loans                  = COUNT_BIG(*),
        funded_amount          = SUM(l.funded_amount),
        resolved_loans         = SUM(CAST(l.is_resolved AS int)),
        defaulted_loans        = SUM(CAST(l.is_default AS int)),
        default_rate           = CAST(SUM(CAST(l.is_default AS int)) * 1.0 / NULLIF(SUM(CAST(l.is_resolved AS int)), 0) AS decimal(7,4)),
        defaults_to_date_rate  = CAST(SUM(CAST(l.is_default AS int)) * 1.0 / COUNT_BIG(*) AS decimal(7,4)),
        share_resolved         = CAST(SUM(CAST(l.is_resolved AS int)) * 1.0 / COUNT_BIG(*) AS decimal(7,4)),
        fully_matured          = CAST(MIN(CAST(l.is_matured AS int)) AS bit)
    FROM dw.loan AS l
    WHERE l.term_months = @term_months
      AND (@grade IS NULL OR l.grade = @grade)
    GROUP BY IIF(@period = 'year', CAST(l.vintage_year AS varchar(7)), CAST(l.vintage_quarter AS varchar(7)))
    ORDER BY vintage;
END;
GO

CREATE OR ALTER PROCEDURE rpt.usp_default_rate_grade_by_vintage
    @term_months tinyint = 36
AS
BEGIN
    SET NOCOUNT ON;

    IF @term_months NOT IN (36, 60)
        THROW 50220, N'@term_months must be 36 or 60.', 1;

    SELECT
        l.grade,
        l.vintage_year,
        loans           = COUNT_BIG(*),
        defaulted_loans = SUM(CAST(l.is_default AS int)),
        default_rate    = CAST(SUM(CAST(l.is_default AS int)) * 1.0 / NULLIF(SUM(CAST(l.is_resolved AS int)), 0) AS decimal(7,4)),
        share_resolved  = CAST(SUM(CAST(l.is_resolved AS int)) * 1.0 / COUNT_BIG(*) AS decimal(7,4))
    FROM dw.loan AS l
    WHERE l.term_months = @term_months
    GROUP BY l.grade, l.vintage_year
    ORDER BY l.grade, l.vintage_year;
END;
GO

/*
    Cumulative share of each vintage that has defaulted, by months on book.
    Timing uses months from issue to last payment, the usual approximation for
    Lending Club data, which has no charge-off date. Each vintage's curve stops at the
    age of its youngest loans, so every point is fully observed.
*/
CREATE OR ALTER PROCEDURE rpt.usp_vintage_curve
    @term_months        tinyint  = 36,
    @max_months_on_book smallint = 60
AS
BEGIN
    SET NOCOUNT ON;

    IF @term_months NOT IN (36, 60)
        THROW 50230, N'@term_months must be 36 or 60.', 1;
    IF @max_months_on_book NOT BETWEEN 1 AND 120
        THROW 50231, N'@max_months_on_book must be between 1 and 120.', 1;

    DECLARE @as_of_month date = (SELECT as_of_month FROM dw.portfolio_snapshot);

    WITH vintage AS
    (
        SELECT
            l.vintage_year,
            loans           = COUNT_BIG(*),
            observed_months = MIN(DATEDIFF(MONTH, l.issue_month, @as_of_month))
        FROM dw.loan AS l
        WHERE l.term_months = @term_months
        GROUP BY l.vintage_year
    ),
    defaults_by_month AS
    (
        SELECT l.vintage_year, l.months_on_book_at_last_payment AS months_on_book, defaults = COUNT_BIG(*)
        FROM dw.loan AS l
        WHERE l.term_months = @term_months AND l.is_default = 1
        GROUP BY l.vintage_year, l.months_on_book_at_last_payment
    ),
    curve AS
    (
        SELECT
            v.vintage_year,
            months_on_book = CAST(m.value AS smallint),
            v.loans,
            v.observed_months,
            cumulative_defaults = SUM(COALESCE(d.defaults, 0)) OVER (
                PARTITION BY v.vintage_year ORDER BY m.value ROWS UNBOUNDED PRECEDING)
        FROM vintage AS v
        CROSS JOIN GENERATE_SERIES(0, CAST(@max_months_on_book AS int)) AS m
        LEFT JOIN defaults_by_month AS d
            ON d.vintage_year = v.vintage_year AND d.months_on_book = m.value
    )
    SELECT
        vintage_year,
        months_on_book,
        loans,
        cumulative_defaults,
        cumulative_default_rate = CAST(cumulative_defaults * 1.0 / loans AS decimal(7,4))
    FROM curve
    WHERE months_on_book <= observed_months
    ORDER BY vintage_year, months_on_book;
END;
GO

CREATE OR ALTER PROCEDURE rpt.usp_region_summary
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        r.region_code,
        r.region_name,
        loans          = COUNT_BIG(*),
        funded_amount  = SUM(l.funded_amount),
        default_rate   = CAST(SUM(CAST(l.is_default AS int)) * 1.0 / NULLIF(SUM(CAST(l.is_resolved AS int)), 0) AS decimal(7,4)),
        loss_rate      = CAST(SUM(l.principal_loss) / NULLIF(SUM(IIF(l.is_resolved = 1, l.funded_amount, 0)), 0) AS decimal(7,4))
    FROM dw.loan AS l
    JOIN ref.region AS r ON r.region_code = l.region_code
    GROUP BY r.region_code, r.region_name
    ORDER BY r.region_name;
END;
GO

/*
    Power BI import: the loan book pre-aggregated to month x term x sub-grade x state x
    status group (about 353,000 rows instead of 2.26M, and far narrower). DAX measures turn the
    additive columns into rates, so slicing by any of these columns stays correct.
*/
CREATE OR ALTER PROCEDURE rpt.usp_loan_book_for_bi
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        l.issue_month,
        l.term_months,
        l.grade,
        l.sub_grade,
        l.state_code,
        l.status_group,
        l.is_matured,
        loans                      = COUNT_BIG(*),
        resolved_loans             = SUM(CAST(l.is_resolved AS int)),
        defaulted_loans            = SUM(CAST(l.is_default AS int)),
        funded_amount              = SUM(l.funded_amount),
        resolved_funded_amount     = SUM(IIF(l.is_resolved = 1, l.funded_amount, 0)),
        principal_loss             = SUM(l.principal_loss),
        outstanding_principal      = SUM(l.outstanding_principal),
        interest_rate_x_funded     = SUM(l.interest_rate_pct * l.funded_amount)
    FROM dw.loan AS l
    GROUP BY l.issue_month, l.term_months, l.grade, l.sub_grade, l.state_code, l.status_group, l.is_matured;
END;
GO

CREATE OR ALTER PROCEDURE rpt.usp_dim_geography
AS
BEGIN
    SET NOCOUNT ON;

    SELECT s.state_code, s.state_name, s.region_code, r.region_name
    FROM ref.us_state AS s
    JOIN ref.region AS r ON r.region_code = s.region_code
    ORDER BY s.state_code;
END;
GO

CREATE OR ALTER PROCEDURE rpt.usp_snapshot
AS
BEGIN
    SET NOCOUNT ON;

    SELECT as_of_month, loans, built_at_utc FROM dw.portfolio_snapshot;
END;
GO
