/*
    020_staging.sql
    stg.loan holds one row per Lending Club loan with the 22 columns the report uses,
    already typed by the loader. It is truncated and reloaded on every `make load`.
*/
IF OBJECT_ID(N'stg.loan', N'U') IS NULL
BEGIN
    CREATE TABLE stg.loan
    (
        loan_id                  bigint        NOT NULL,
        loan_amount              decimal(12,2) NOT NULL,
        funded_amount            decimal(12,2) NOT NULL,
        term_months              tinyint       NOT NULL,
        interest_rate_pct        decimal(5,2)  NOT NULL,
        installment              decimal(10,2) NOT NULL,
        grade                    char(1)       NOT NULL,
        sub_grade                char(2)       NOT NULL,
        employment_years         tinyint       NULL,
        home_ownership           varchar(10)   NULL,
        annual_income            decimal(14,2) NULL,
        verification_status      varchar(20)   NULL,
        issue_month              date          NOT NULL,
        loan_status              varchar(60)   NOT NULL,
        purpose                  varchar(30)   NULL,
        state_code               char(2)       NOT NULL,
        debt_to_income           decimal(7,2)  NULL,
        fico_low                 smallint      NULL,
        total_received_principal decimal(12,2) NOT NULL,
        recoveries               decimal(12,2) NOT NULL,
        last_payment_month       date          NULL,
        outstanding_principal    decimal(12,2) NOT NULL,
        CONSTRAINT pk_stg_loan PRIMARY KEY CLUSTERED (loan_id)
    );
END;
GO

IF OBJECT_ID(N'etl.load_log', N'U') IS NULL
BEGIN
    CREATE TABLE etl.load_log
    (
        load_id        int IDENTITY(1,1) NOT NULL CONSTRAINT pk_load_log PRIMARY KEY,
        source_file    nvarchar(260)     NOT NULL,
        loans_loaded   int               NOT NULL,
        footer_rows    int               NOT NULL,
        rejected_rows  int               NOT NULL,
        loaded_at_utc  datetime2(0)      NOT NULL CONSTRAINT df_load_log_loaded_at DEFAULT (SYSUTCDATETIME()),
        loaded_by      sysname           NOT NULL CONSTRAINT df_load_log_loaded_by DEFAULT (SUSER_SNAME())
    );
END;
GO

CREATE OR ALTER PROCEDURE etl.usp_record_load
    @source_file   nvarchar(260),
    @loans_loaded  int,
    @footer_rows   int,
    @rejected_rows int
AS
BEGIN
    SET NOCOUNT ON;

    IF @loans_loaded < 0 OR @footer_rows < 0 OR @rejected_rows < 0
        THROW 50001, N'Row counts cannot be negative.', 1;

    INSERT etl.load_log (source_file, loans_loaded, footer_rows, rejected_rows)
    VALUES (@source_file, @loans_loaded, @footer_rows, @rejected_rows);
END;
GO
