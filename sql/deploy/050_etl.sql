/*
    050_etl.sql
    etl.usp_build_loan_book rebuilds dw.loan from stg.loan in one transaction.
    It refuses to run if staging holds a status or state the reference tables don't know,
    so a new Lending Club status can never be silently counted as "not defaulted".
*/
CREATE OR ALTER PROCEDURE etl.usp_build_loan_book
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM stg.loan)
        THROW 50100, N'stg.loan is empty. Run the loader first (make load).', 1;

    DECLARE @unknown nvarchar(2000);

    SELECT @unknown = STRING_AGG(CONVERT(nvarchar(max), s.loan_status), N', ')
    FROM (SELECT DISTINCT loan_status FROM stg.loan) AS s
    WHERE NOT EXISTS (SELECT 1 FROM ref.loan_status AS r WHERE r.loan_status = s.loan_status);

    IF @unknown IS NOT NULL
    BEGIN
        SET @unknown = N'Unmapped loan_status values (add them to ref.loan_status): ' + @unknown;
        THROW 50101, @unknown, 1;
    END;

    SELECT @unknown = STRING_AGG(CONVERT(nvarchar(max), s.state_code), N', ')
    FROM (SELECT DISTINCT state_code FROM stg.loan) AS s
    WHERE NOT EXISTS (SELECT 1 FROM ref.us_state AS r WHERE r.state_code = s.state_code);

    IF @unknown IS NOT NULL
    BEGIN
        SET @unknown = N'Unmapped state codes (add them to ref.us_state): ' + @unknown;
        THROW 50102, @unknown, 1;
    END;

    -- The data has no explicit as-of date; the latest payment month is the best evidence of it.
    DECLARE @as_of_month date =
        (SELECT MAX(COALESCE(last_payment_month, issue_month)) FROM stg.loan);

    BEGIN TRANSACTION;

    TRUNCATE TABLE dw.loan;

    INSERT dw.loan WITH (TABLOCK)
    (
        loan_id, issue_month, vintage_year, vintage_quarter, term_months, grade, sub_grade,
        interest_rate_pct, funded_amount, state_code, region_code, purpose, home_ownership,
        annual_income, debt_to_income, fico_low, loan_status, status_group, is_default,
        is_resolved, is_matured, months_on_book_at_last_payment, principal_loss, outstanding_principal
    )
    SELECT
        s.loan_id,
        s.issue_month,
        YEAR(s.issue_month),
        CONCAT(YEAR(s.issue_month), '-Q', DATEPART(QUARTER, s.issue_month)),
        s.term_months,
        s.grade,
        s.sub_grade,
        s.interest_rate_pct,
        s.funded_amount,
        s.state_code,
        st.region_code,
        s.purpose,
        s.home_ownership,
        s.annual_income,
        s.debt_to_income,
        s.fico_low,
        s.loan_status,
        ls.status_group,
        ls.is_default,
        ls.is_resolved,
        CASE WHEN DATEADD(MONTH, s.term_months, s.issue_month) <= @as_of_month THEN 1 ELSE 0 END,
        DATEDIFF(MONTH, s.issue_month, COALESCE(s.last_payment_month, s.issue_month)),
        CASE WHEN ls.is_default = 1
             THEN GREATEST(s.funded_amount - s.total_received_principal - s.recoveries, 0)
             ELSE 0
        END,
        s.outstanding_principal
    FROM stg.loan AS s
    JOIN ref.loan_status AS ls ON ls.loan_status = s.loan_status
    JOIN ref.us_state    AS st ON st.state_code  = s.state_code;

    DECLARE @loans int = @@ROWCOUNT;

    DELETE dw.portfolio_snapshot;
    INSERT dw.portfolio_snapshot (snapshot_id, as_of_month, loans, built_at_utc)
    VALUES (1, @as_of_month, @loans, SYSUTCDATETIME());

    COMMIT TRANSACTION;

    SELECT loans = @loans, as_of_month = @as_of_month;
END;
GO
