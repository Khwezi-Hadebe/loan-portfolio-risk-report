# Loan Portfolio Risk Report

I built a credit risk report on Lending Club's public loan book: 2.26 million personal loans issued in the US from 2007 to 2018. The data sits in SQL Server, stored procedures do all the risk calculations and feed a Power BI report, and row-level security means a regional analyst only ever sees their own region's loans. A small C# console app downloads the 1.6 GB CSV and bulk-loads it.

The two questions the report answers are the ones a credit risk team asks every month: **how does default rate change with risk grade**, and **are newer loans (vintages) performing better or worse than older ones?**

## Why it matters in South Africa

Unsecured personal lending is a big and sensitive part of South African credit. African Bank went into curatorship in 2014 after a period of fast growth in unsecured loans followed by rising defaults. That is the pattern vintage analysis exists to catch early: each new batch of loans quietly performing a bit worse than the last. Since IFRS 9 came into force in 2018, South African banks must also hold provisions for expected credit losses, and default rates by grade and vintage are standard inputs to those models. The National Credit Regulator's quarterly Consumer Credit Market Report tracks the same kind of numbers at a national level.

Banks here organise credit teams by region or province, and POPIA expects access to personal information to be limited to people who need it. Row-level security in the database is a clean way to enforce that: the rule lives in one place instead of in every report.

I couldn't find a public South African loan-level dataset with outcomes, so I used Lending Club. It is real, large and well documented, and the SQL carries over directly to any lender's loan table. US Census regions stand in for provinces.

## What I found

All numbers come from `make findings` (`sql/analysis/findings.sql`), which only calls the `rpt` stored procedures. The data runs to March 2019 (the latest payment date in the file).

**1. The book.** 2,260,668 loans, $34.0 billion funded. 1,348,099 loans have a known outcome; 269,360 of them defaulted, a default rate of 20.0% on resolved loans and a principal loss rate of 13.8%.

**2. Grade predicts default very well, and the pricing follows it.** For 36-month loans that have reached the end of their term, the default rate rises steadily from grade A to G, and so does the interest rate:

| Grade | Matured 36-month loans | Default rate | Loss rate | Avg interest rate |
|-------|-----------------------:|-------------:|----------:|------------------:|
| A     | 167,725 |  5.5% |  2.4% |  7.1% |
| B     | 245,002 | 11.4% |  5.4% | 10.7% |
| C     | 186,775 | 18.4% |  9.4% | 13.9% |
| D     |  86,246 | 24.0% | 13.7% | 17.2% |
| E     |  25,211 | 29.7% | 18.1% | 19.9% |
| F     |   5,391 | 34.4% | 23.0% | 23.5% |
| G     |     939 | 41.2% | 26.7% | 25.1% |

At the same grade, 60-month loans default more than 36-month ones (grade A: 8.3% against 5.5%).

**3. Vintages tell the story of the lender.** Default rates on 36-month loans: 26.2% for 2007 and 20.7% for 2008 (the financial crisis), down to 10.9% for 2010 and 10.6% for 2011, when credit was tight. Then they climb as Lending Club grew from 14,101 loans in 2011 to 283,173 in 2015: 12.3% (2013), 13.7% (2014), 14.9% (2015).

**4. The same grade meant more risk over time.** This is the finding I'd raise first with a credit committee. Holding the grade fixed, defaults rose from the 2013 to the 2015 vintage:

| Grade | 2013 | 2014 | 2015 |
|-------|-----:|-----:|-----:|
| A     |  4.6% |  5.4% |  5.4% |
| C     | 15.3% | 17.2% | 19.4% |
| E     | 23.3% | 27.0% | 32.8% |
| G     | 26.7% | 36.3% | 46.1% |

Grade A held steady, but the riskier grades drifted a long way. A grade E loan from 2015 defaulted more often than a grade F or G loan from 2013. Anyone pricing or provisioning off the grade label alone would have been caught out.

**5. Young vintages need curves, not a single rate.** The 2016 and 2017 vintages have not finished, so a plain default rate is misleading: the loans that resolve early include a disproportionate share of the failures. Comparing vintages at the same age avoids that. Cumulative defaults at 12 and 24 months on book, 36-month loans:

| Vintage | 12 months | 24 months |
|---------|----------:|----------:|
| 2013    | 4.2% |  9.5% |
| 2014    | 4.7% | 10.5% |
| 2015    | 5.3% | 11.6% |
| 2016    | 6.3% | 12.5% |
| 2017    | 5.7% | not reached |

2016 was the worst vintage at both ages. 2017 was slightly better than 2016 at 12 months but still worse than 2013 to 2015.

**6. Regions differ far less than grades.** Default rates range from 18.8% (West) to 20.6% (South and Northeast), a gap of under 2 percentage points, against 36 points between grades A and G. Region-level security here is about who may see the data, not because regions behave very differently.

**What I would recommend:** monitor each new vintage at fixed ages (6, 12 and 24 months on book) against earlier vintages of the *same grade*, and re-calibrate the grades when they drift. A 12-month check would have flagged the 2015 and 2016 deterioration well before those loans matured.

## Architecture

```mermaid
flowchart LR
    A[Lending Club CSV<br/>Hugging Face mirror] -->|loanrisk download<br/>SHA-256 verified| B[data/raw]
    B -->|loanrisk load<br/>CsvHelper + SqlBulkCopy| C[(stg.loan)]
    C -->|etl.usp_build_loan_book| E[(dw.loan<br/>columnstore)]
    R[(ref tables<br/>status rules, regions)] --> E
    S[sec.region_access] -.->|security policy<br/>filters by region| E
    E -->|rpt.usp_* procedures| F[make findings]
    E -->|rpt.usp_* as powerbi_reader| D[Power BI model<br/>+ Regional analyst role]
    S -.->|rpt.usp_user_region_map| D
```

SQL Server is the only place business logic lives. The C# loader moves and types data; Power BI only sums additive columns and divides.

```
├── src/LoanRisk.Loader/         C# console app (`loanrisk`)
│   ├── Config/                  settings from environment / .env, dataset URL and checksum
│   ├── Csv/                     field parsers and the streaming CSV reader
│   ├── Data/                    SQL script runner, deployer, SqlBulkCopy staging loader
│   ├── Download/                download with SHA-256 check
│   ├── Domain/LoanRecord.cs     one typed loan
│   ├── LoadWorkflow.cs          CSV -> stg.loan -> etl.usp_build_loan_book
│   └── Cli.cs                   command name -> handler
├── sql/deploy/                  010 to 080: schemas, tables, rules, ETL, reports, security
├── sql/analysis/findings.sql    the numbers in this README
├── sql/admin/                   Power BI login script
├── tests/LoanRisk.Loader.Tests/       unit tests (no database)
├── tests/LoanRisk.IntegrationTests/   SQL Server tests (throwaway database)
├── tests/fixtures/              seven hand-written loans with worked answers
├── docs/powerbi/                Power Query, DAX, roles, theme and build guide
└── docker-compose.yml           SQL Server 2022
```

## Tech stack

| Part      | Tool                                                                  |
|-----------|-----------------------------------------------------------------------|
| Database  | SQL Server 2022 Developer edition (CU27) in Docker                    |
| SQL       | T-SQL: stored procedures, row-level security, columnstore, `GENERATE_SERIES`, `MERGE` |
| Loader    | C# on .NET 10 (LTS), Microsoft.Data.SqlClient 8, CsvHelper 33         |
| Tests     | xUnit v3 on Microsoft Testing Platform                                |
| Reporting | Power BI Desktop (build guide, Power Query, DAX and theme in the repo) |
| Tooling   | Make, `dotnet format` with analyzers as errors, GitHub Actions        |

## Data

Lending Club's public "accepted loans 2007 to 2018Q4" file: 2,260,668 loans and 151 columns, 1.6 GB. It is the same file as Kaggle's `wordsforthewise/lending-club`, downloaded from a public Hugging Face mirror so no Kaggle login is needed. The loader checks its SHA-256 before using it. The data is not committed (`data/raw/` is git-ignored).

The loader keeps 22 of the 151 columns: amounts, term, rate, grade, issue month, status, state, income, FICO and the repayment fields needed to measure losses. The last 33 lines of the file are "Total amount funded in policy code..." summaries, which the loader recognises and skips. Any other row that fails to parse is counted and reported rather than silently dropped (on the real file that number is zero).

## Risk model

All the business rules are in T-SQL, in `sql/deploy/`. Every script is safe to re-run: tables are created only if missing, code uses `CREATE OR ALTER`, and reference data is merged, so redeploying after a procedure change keeps the loaded data.

| Script               | What it creates                                                                 |
|----------------------|---------------------------------------------------------------------------------|
| `010_schemas.sql`    | `stg` and `etl` schemas                                                         |
| `020_staging.sql`    | `stg.loan`, `etl.load_log`, `etl.usp_record_load`                               |
| `030_reference.sql`  | `ref.region`, `ref.us_state` (US Census regions), `ref.loan_status` (the default rules) |
| `040_warehouse.sql`  | `dw.loan` (one row per loan, clustered columnstore), `dw.portfolio_snapshot`    |
| `050_etl.sql`        | `etl.usp_build_loan_book`: rebuilds `dw.loan` in one transaction, and stops if it meets a status or state it has no rule for |
| `060_reporting.sql`  | The `rpt.usp_*` report procedures                                               |
| `070_security.sql`   | Row-level security: `sec.region_access`, the predicate function, the security policy, roles and demo users |
| `080_powerbi.sql`    | Procedures shaped for the Power BI model (region dimension, region-split vintage curve, UPN access map) |

### Definitions I chose

- **Defaulted:** `Charged Off`, `Default` (121+ days late) or the 2007 to 2010 "Does not meet the credit policy. Status:Charged Off". These rules are rows in `ref.loan_status`, not `CASE` statements.
- **Resolved:** the outcome is known: paid off or defaulted.
- **Default rate:** defaulted loans divided by *resolved* loans. Counting loans that are still running would make recent vintages look safer than they are, just because they haven't had time to fail.
- **Matured:** the full term has passed by the data's as-of month (March 2019). Grade comparisons use matured loans only, so every loan has had its full chance to default.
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
| `rpt.usp_loan_book_for_bi`              | The loan book pre-aggregated for Power BI (353,112 rows)      |
| `rpt.usp_vintage_curve_for_bi`          | The vintage curve split by region, so Power BI's role can filter it |
| `rpt.usp_dim_geography`, `rpt.usp_dim_region`, `rpt.usp_snapshot` | Lookups for the report             |
| `rpt.usp_user_region_map`               | UPN to region map for the Power BI role (service account only) |
| `rpt.usp_my_access`                     | Who am I, and which regions can I see                          |

Every procedure checks its parameters and raises a numbered error (`THROW 50xxx`) with a plain message if they are wrong.

## Row-level security

Regional credit teams should see their own region's loans and nothing else. I used SQL Server's built-in row-level security rather than a `WHERE region = @region` parameter, because a parameter only protects the procedures that remember to use it.

- `sec.region_access` lists which regions each person may see. Admins change it with `sec.usp_grant_region` and `sec.usp_revoke_region`.
- `sec.fn_region_filter` is an inline, schema-bound predicate function. A row is visible if the caller is `db_owner`, is in the `risk_all_regions` role, or has a row in `sec.region_access` for that loan's region.
- The security policy `sec.region_policy` attaches it to `dw.loan` as a filter predicate. Every query, including the ones inside the `rpt` procedures, is filtered.
- Report users are in `risk_reader`, which has `EXECUTE` on the `rpt` schema only. They can't `SELECT` from `dw.loan` directly (error 229); the procedures reach it through ownership chaining, and the policy still filters by the *calling* user.
- Someone with no access rows sees zero loans: the policy fails closed.

Try it after `make deploy load`:

```bash
make sql Q="EXECUTE AS USER = 'analyst_west'; EXEC rpt.usp_region_summary; REVERT;"
# one row: West, 581,232 loans
make sql Q="EXECUTE AS USER = 'head_of_credit'; EXEC rpt.usp_region_summary; REVERT;"
# four rows
```

Demo users (database users without logins, for `EXECUTE AS`): `analyst_northeast`, `analyst_midwest`, `analyst_south`, `analyst_west`, `head_of_credit` (all regions) and `no_access_user`.

Power BI viewers don't connect to SQL Server as themselves, so the report has a matching role that reads the same `sec.region_access` table by sign-in name (UPN). The details are in [`docs/powerbi/README.md`](docs/powerbi/README.md#5-row-level-security).

## Power BI report

I can't commit a `.pbix`, so [`docs/powerbi/`](docs/powerbi/) holds everything needed to build it: Power Query code for each table (every query is one `EXEC rpt.usp_*` call), all the DAX measures, the two security roles, a theme file and a page-by-page layout for five pages: portfolio overview, default rate by grade, vintage analysis, vintage curves, and regions and access. Screenshots will go in [`docs/screenshots/`](docs/screenshots/) once the report is built.

The theme uses a cream, navy and orange palette (60/30/10). The hex values live only in `docs/powerbi/theme/loan-risk-theme.json`, and a unit test checks that no DAX file hard-codes a colour.

## Run it locally

You need Docker Desktop and the .NET 10 SDK. Everything runs on your machine; there are no cloud services or accounts.

```bash
make setup      # creates .env from .env.example, restores and builds
# edit .env: set MSSQL_SA_PASSWORD and POWERBI_READER_PASSWORD
make up         # start SQL Server 2022 in Docker and wait until it is healthy
make download   # 1.6 GB CSV into data/raw, checksum-verified (skips if already there)
make deploy     # create the database and run sql/deploy/*.sql
make load       # bulk-load all 2.26M loans into stg.loan and build dw.loan (about 3 minutes on my laptop)
make findings   # print the numbers quoted in this README
make powerbi-login      # create the powerbi_reader login for Power BI Desktop
make test       # 58 unit tests, no database needed
make test-integration   # 35 SQL Server tests in a throwaway database
```

`make help` lists every command. For a quick first run, set `LOANRISK_MAX_ROWS=200000` in `.env` before `make load`. `make sql Q="..."` runs a query with the `sqlcmd` that ships inside the SQL Server container, so you don't need to install any SQL tools.

The integration tests create `loan_portfolio_risk_report_test`, deploy every script into it, load the seven-loan fixture in `tests/fixtures/` through the real loader and check each procedure against numbers I worked out by hand ([`tests/fixtures/README.md`](tests/fixtures/README.md)). They also run every report procedure as each demo user to prove the security policy. They drop the database when they finish, and skip with the reason if SQL Server isn't running (in CI they fail instead).

### Database and services

| What                      | Where                                                         |
|---------------------------|---------------------------------------------------------------|
| SQL Server 2022 Developer | Docker container `loanrisk-mssql`, port 1433, volume `mssql-data` |
| Database                  | `loan_portfolio_risk_report`                                  |
| Test database             | `loan_portfolio_risk_report_test` (created and dropped by the integration tests) |
| Admin login               | `sa`, password from `MSSQL_SA_PASSWORD` in `.env`             |
| Power BI login            | `powerbi_reader` (created by `make powerbi-login`), password from `POWERBI_READER_PASSWORD` |
| Database roles            | `risk_reader` (EXECUTE on `rpt`), `risk_all_regions` (sees every region) |

`make down` stops the container and keeps the data; `docker compose down -v` deletes the volume too.

## Design decisions

- **Business rules as data.** What counts as a default, and which region a state is in, are rows in `ref` tables. The ETL refuses to run if it finds a status with no rule, so a new Lending Club status can't silently be counted as "not defaulted".
- **Stored procedures as the only interface.** Report users and Power BI get `EXECUTE` on `rpt` and nothing else. That gives one tested definition of each metric, and lets me change the SQL behind a report without touching the `.pbix`.
- **Additive extract for Power BI.** `rpt.usp_loan_book_for_bi` returns counts and sums, never rates, so DAX can re-aggregate correctly at any level. Pre-aggregating cuts 2.26M loans to 353,000 rows.
- **C# only where it helps.** Parsing 2.26M rows and streaming them through `SqlBulkCopy` in 50,000-row batches is a good job for a small typed console app; analysis isn't.
- **Columnstore for the warehouse table.** The report scans millions of rows but only a few columns at a time.

## Limitations

- Lending Club is a US marketplace lender, not a South African bank, and the data only includes loans that were approved.
- Default timing is approximated from the last payment date.
- Principal loss ignores collection costs and the time value of money; it is not an IFRS 9 expected credit loss.
- Recoveries keep arriving after charge-off, so loss rates for the most recent defaults are slightly overstated.

## Next steps

- Build the report in Power BI Desktop and add screenshots (see [`NEXT_STEPS.md`](NEXT_STEPS.md)).
- Add a probability-of-default model (for example logistic regression on FICO, DTI, income and purpose) and compare its ranking with Lending Club's grades, especially for the 2015 and 2016 vintages where the grades drifted.
- Add 6-month and 12-month early-warning checks per grade and vintage as a stored procedure that flags vintages running above the previous year's curve.
- Use tSQLt for unit tests that live inside the database, next to the integration tests.
