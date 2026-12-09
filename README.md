# Loan Portfolio Risk Report

A credit risk report on Lending Club's public loan book (about 2.26 million loans issued from 2007 to 2018). The data lives in SQL Server, stored procedures feed a Power BI report, and row-level security limits each regional analyst to their own region's loans. A small C# console app downloads and loads the CSV.

> Status: work in progress. This README grows with each milestone.

## The problem

A credit risk team needs to answer two questions every month: which kinds of loan go bad, and are newer loans doing better or worse than older ones? The standard way to answer them is default rates by risk grade and by vintage (the period a loan was issued in). Regional managers should only see their own region's book.

## Architecture (planned)

```mermaid
flowchart LR
    A[Lending Club CSV<br/>Hugging Face mirror] -->|loanrisk download<br/>SHA-256 verified| B[data/raw]
    B -->|loanrisk load<br/>CsvHelper + SqlBulkCopy| C[(stg.loan)]
    C -->|etl.usp_build_loan_book| E[(dw.loan<br/>columnstore)]
    R[(ref tables<br/>status rules, regions)] --> E
    E -->|rpt.usp_* procedures| F[make findings]
    E -.->|to come| D[Power BI report]
```

## Tech stack

| Part          | Tool                                                  |
|---------------|-------------------------------------------------------|
| Database      | SQL Server 2022 Developer edition in Docker           |
| SQL           | T-SQL: stored procedures, row-level security          |
| Loader        | C# on .NET 10 (LTS), Microsoft.Data.SqlClient         |
| Tests         | xUnit v3                                              |
| Reporting     | Power BI Desktop (build guide, DAX and theme in repo) |

## Data

Lending Club's public "accepted loans 2007 to 2018Q4" file: 2,260,668 loans and 151 columns, 1.6 GB. It is the same file as Kaggle's `wordsforthewise/lending-club`, downloaded from a public Hugging Face mirror so no Kaggle login is needed. The loader checks its SHA-256 before using it. The data is not committed (`data/raw/` is git-ignored).

The loader keeps 22 of the 151 columns: amounts, term, rate, grade, issue month, status, state, income, FICO and the repayment fields needed to measure losses. The last 33 lines of the file are "Total amount funded in policy code..." summaries, which the loader recognises and skips. Any other row that fails to parse is counted and reported rather than silently dropped (on the real file that number is zero).

## Risk model

All the business rules are in T-SQL, in `sql/deploy/`. The C# loader only moves and types data.

| Script               | What it creates                                                                 |
|----------------------|---------------------------------------------------------------------------------|
| `010_schemas.sql`    | `stg` and `etl` schemas                                                         |
| `020_staging.sql`    | `stg.loan`, `etl.load_log`, `etl.usp_record_load`                               |
| `030_reference.sql`  | `ref.region`, `ref.us_state` (US Census regions), `ref.loan_status` (the default rules) |
| `040_warehouse.sql`  | `dw.loan` (one row per loan, clustered columnstore), `dw.portfolio_snapshot`    |
| `050_etl.sql`        | `etl.usp_build_loan_book`: rebuilds `dw.loan` in one transaction, and stops if it meets a status or state it has no rule for |
| `060_reporting.sql`  | The `rpt.usp_*` procedures below                                                |

### Definitions I chose

- **Defaulted:** `Charged Off`, `Default` (121+ days late) or the 2007 to 2010 "Does not meet the credit policy. Status:Charged Off". These rules are rows in `ref.loan_status`, not `CASE` statements.
- **Resolved:** the outcome is known: paid off or defaulted.
- **Default rate:** defaulted loans divided by *resolved* loans. Counting loans that are still running would make recent vintages look safer than they are, just because they haven't had time to fail.
- **Matured:** the full term has passed by the data's as-of month (March 2019, the latest payment date in the file). Grade comparisons use matured loans only, so every loan has had its full chance to default.
- **Vintage:** the year (or quarter) a loan was issued. 36-month and 60-month loans are never mixed in one vintage.
- **Principal loss:** for defaulted loans, funded amount minus principal repaid minus recoveries.
- **Months on book at default:** Lending Club gives no charge-off date, so I use months from issue to the last payment. That is the usual approximation for this data, and the vintage curves depend on it.

### Stored procedures

| Procedure                               | Returns                                                       |
|-----------------------------------------|---------------------------------------------------------------|
| `rpt.usp_portfolio_summary`             | One row of headline numbers                                   |
| `rpt.usp_default_rate_by_grade`         | Default and loss rate by grade or sub-grade (`@term_months`, `@matured_only`, `@by_sub_grade`) |
| `rpt.usp_default_rate_by_vintage`       | Default rate by issue year or quarter (`@term_months`, `@grade`, `@period`) |
| `rpt.usp_default_rate_grade_by_vintage` | Grade by vintage-year matrix                                  |
| `rpt.usp_vintage_curve`                 | Cumulative default rate by months on book, per vintage        |
| `rpt.usp_region_summary`                | Loans, default rate and loss rate by region                   |
| `rpt.usp_loan_book_for_bi`              | The loan book pre-aggregated for Power BI (about 353,000 rows) |
| `rpt.usp_dim_geography`, `rpt.usp_snapshot` | Lookups for the report                                   |

Every procedure checks its parameters and raises a numbered error (`THROW 502xx`) with a plain message if they are wrong.

## Run it locally

You need Docker Desktop and the .NET 10 SDK. Everything runs on your machine; there are no cloud services.

```bash
make setup      # creates .env from .env.example, restores and builds
# edit .env and set your own MSSQL_SA_PASSWORD
make up         # start SQL Server 2022 in Docker and wait until it is healthy
make download   # 1.6 GB CSV into data/raw, checksum-verified (skips if already there)
make deploy     # create the database and run sql/deploy/*.sql
make load       # bulk-load all 2.26M loans into stg.loan and build dw.loan (about 3 minutes on my laptop)
make findings   # print the numbers quoted in this README
make test       # unit tests, no database needed
make test-integration   # SQL Server tests in a throwaway database
```

The integration tests create `loan_portfolio_risk_report_test`, deploy every script into it, load the seven-loan fixture in `tests/fixtures/` through the real loader and check each procedure against numbers I worked out by hand. They drop the database when they finish, and skip (with the reason) if SQL Server isn't running.

For a quick first run, set `LOANRISK_MAX_ROWS=200000` in `.env` before `make load`.

`make sql Q="SELECT COUNT(*) FROM stg.loan"` runs a query with the `sqlcmd` that ships inside the SQL Server container, so you don't need to install any SQL tools.

### Database and services

| What                      | Where                                                         |
|---------------------------|---------------------------------------------------------------|
| SQL Server 2022 Developer | Docker container `loanrisk-mssql`, port 1433, volume `mssql-data` |
| Database                  | `loan_portfolio_risk_report`                                  |
| Test database             | `loan_portfolio_risk_report_test` (created and dropped by the integration tests) |
| Login                     | `sa`, password from `MSSQL_SA_PASSWORD` in `.env`             |

## Next steps

To come: row-level security by region, the Power BI build guide, and a write-up of the findings.
