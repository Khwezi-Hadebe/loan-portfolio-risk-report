# Loan Portfolio Risk Report

A credit risk report on Lending Club's public loan book (about 2.26 million loans issued from 2007 to 2018). The data lives in SQL Server, stored procedures feed a Power BI report, and row-level security limits each regional analyst to their own region's loans. A small C# console app downloads and loads the CSV.

> Status: work in progress. This README grows with each milestone.

## The problem

A credit risk team needs to answer two questions every month: which kinds of loan go bad, and are newer loans doing better or worse than older ones? The standard way to answer them is default rates by risk grade and by vintage (the period a loan was issued in). Regional managers should only see their own region's book.

## Architecture (planned)

```mermaid
flowchart LR
    A[Lending Club CSV<br/>Hugging Face mirror] -->|C# loader<br/>download + SHA-256| B[data/raw]
    B -->|C# loader<br/>SqlBulkCopy| C[(SQL Server 2022<br/>in Docker)]
    C -->|stored procedures| D[Power BI report]
```

## Tech stack

| Part          | Tool                                                  |
|---------------|-------------------------------------------------------|
| Database      | SQL Server 2022 Developer edition in Docker           |
| SQL           | T-SQL: stored procedures, row-level security          |
| Loader        | C# on .NET 10 (LTS), Microsoft.Data.SqlClient         |
| Tests         | xUnit v3                                              |
| Reporting     | Power BI Desktop (build guide, DAX and theme in repo) |

## Run it locally

You need Docker Desktop and the .NET 10 SDK.

```bash
make setup    # creates .env from .env.example, restores and builds
# edit .env and set your own MSSQL_SA_PASSWORD
make up       # start SQL Server in Docker and wait until it is healthy
make ping     # check the loader can connect
make test     # unit tests
```

## Next steps

To come: data download and loading, the risk model and stored procedures, row-level security, and the Power BI build guide.
