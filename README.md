# Loan Portfolio Risk Report

A credit risk report on Lending Club's public loan book (about 2.26 million loans issued from 2007 to 2018). The data lives in SQL Server, stored procedures feed a Power BI report, and row-level security limits each regional analyst to their own region's loans. A small C# console app downloads and loads the CSV.

> Status: work in progress. This README grows with each milestone.

## The problem

A credit risk team needs to answer two questions every month: which kinds of loan go bad, and are newer loans doing better or worse than older ones? The standard way to answer them is default rates by risk grade and by vintage (the period a loan was issued in). Regional managers should only see their own region's book.

## Architecture (planned)

```mermaid
flowchart LR
    A[Lending Club CSV<br/>Hugging Face mirror] -->|loanrisk download<br/>SHA-256 verified| B[data/raw]
    B -->|loanrisk load<br/>CsvHelper + SqlBulkCopy| C[(stg.loan<br/>SQL Server 2022 in Docker)]
    C -.->|to come: stored procedures| D[Power BI report]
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

## Run it locally

You need Docker Desktop and the .NET 10 SDK. Everything runs on your machine; there are no cloud services.

```bash
make setup      # creates .env from .env.example, restores and builds
# edit .env and set your own MSSQL_SA_PASSWORD
make up         # start SQL Server 2022 in Docker and wait until it is healthy
make download   # 1.6 GB CSV into data/raw, checksum-verified (skips if already there)
make deploy     # create the database and run sql/deploy/*.sql
make load       # bulk-load all 2.26M loans into stg.loan (about 3 minutes on my laptop)
make test       # unit tests
```

For a quick first run, set `LOANRISK_MAX_ROWS=200000` in `.env` before `make load`.

`make sql Q="SELECT COUNT(*) FROM stg.loan"` runs a query with the `sqlcmd` that ships inside the SQL Server container, so you don't need to install any SQL tools.

### Database and services

| What                      | Where                                                         |
|---------------------------|---------------------------------------------------------------|
| SQL Server 2022 Developer | Docker container `loanrisk-mssql`, port 1433, volume `mssql-data` |
| Database                  | `loan_portfolio_risk_report`                                  |
| Login                     | `sa`, password from `MSSQL_SA_PASSWORD` in `.env`             |

## Next steps

To come: the risk model and stored procedures, row-level security, and the Power BI build guide.
