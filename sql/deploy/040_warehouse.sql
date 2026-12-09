/*
    040_warehouse.sql
    dw.loan is the reporting table: one row per loan, with the risk flags worked out
    once by etl.usp_build_loan_book. A clustered columnstore index suits it: the report
    scans millions of rows but only a handful of columns at a time.
*/
IF OBJECT_ID(N'dw.loan', N'U') IS NULL
BEGIN
    CREATE TABLE dw.loan
    (
        loan_id                        bigint        NOT NULL,
        issue_month                    date          NOT NULL,
        vintage_year                   smallint      NOT NULL,
        vintage_quarter                char(7)       NOT NULL,  -- e.g. 2015-Q4
        term_months                    tinyint       NOT NULL,
        grade                          char(1)       NOT NULL,
        sub_grade                      char(2)       NOT NULL,
        interest_rate_pct              decimal(5,2)  NOT NULL,
        funded_amount                  decimal(12,2) NOT NULL,
        state_code                     char(2)       NOT NULL,
        region_code                    varchar(2)    NOT NULL,
        purpose                        varchar(30)   NULL,
        home_ownership                 varchar(10)   NULL,
        annual_income                  decimal(14,2) NULL,
        debt_to_income                 decimal(7,2)  NULL,
        fico_low                       smallint      NULL,
        loan_status                    varchar(60)   NOT NULL,
        status_group                   varchar(20)   NOT NULL,
        is_default                     bit           NOT NULL,
        is_resolved                    bit           NOT NULL,
        -- The full term has passed by the data's as-of month, so the outcome should be known.
        is_matured                     bit           NOT NULL,
        -- Months from issue to last payment. For defaulted loans this approximates when they stopped paying.
        months_on_book_at_last_payment smallint      NOT NULL,
        -- Defaulted loans only: funded principal not repaid and not recovered.
        principal_loss                 decimal(12,2) NOT NULL,
        outstanding_principal          decimal(12,2) NOT NULL,
        CONSTRAINT pk_dw_loan PRIMARY KEY NONCLUSTERED (loan_id),
        INDEX cci_dw_loan CLUSTERED COLUMNSTORE
    );
END;
GO

IF OBJECT_ID(N'dw.portfolio_snapshot', N'U') IS NULL
BEGIN
    CREATE TABLE dw.portfolio_snapshot
    (
        snapshot_id   tinyint      NOT NULL CONSTRAINT pk_portfolio_snapshot PRIMARY KEY
                                            CONSTRAINT ck_portfolio_snapshot_single_row CHECK (snapshot_id = 1),
        as_of_month   date         NOT NULL,
        loans         int          NOT NULL,
        built_at_utc  datetime2(0) NOT NULL
    );
END;
GO
