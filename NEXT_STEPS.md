# Next steps (by hand)

The database, loader, stored procedures, row-level security and tests all run locally with no accounts. What still needs a person is the Power BI report itself, the screenshots, and a read-through.

## Before pushing

- [ ] Read the README from top to bottom and make sure every sentence sounds like you. Change anything you wouldn't say in an interview. The South African paragraph mentions the NCR, IFRS 9, African Bank and POPIA as context only; there are no South African numbers in this project.
- [ ] Push the commits one at a time, oldest first. After the first push, check that the Mermaid diagrams render on GitHub (`README.md` and `docs/powerbi/README.md`).
- [ ] After the push that includes `.github/workflows/ci.yml` (the last commit), open the Actions tab and check the `ci` run passes. It builds, checks formatting, runs the unit tests, and runs the integration tests against a SQL Server service container. I could not run GitHub Actions locally, so this is the one part of the test setup that hasn't been run.

## Run it yourself once

These all ran successfully when the project was built (macOS on Intel, Docker Desktop, SQL Server 2022 CU27 in Docker, .NET SDK 10.0.404). Running them yourself means you can talk about them from experience:

```bash
cp .env.example .env    # then set MSSQL_SA_PASSWORD and POWERBI_READER_PASSWORD
make setup
make up
make download           # 1.6 GB
make deploy
make load               # about 3 minutes for 2.26M loans
make findings
make test-all           # 58 unit tests + 35 integration tests
make powerbi-login
```

Then try the security demo in the README (`EXECUTE AS USER = 'analyst_west'`).

Passwords: SQL Server needs 8+ characters from three of upper case, lower case, digits and symbols, and the Power BI password must not contain the login name (`powerbi_reader`). If you change `MSSQL_SA_PASSWORD` after the first `make up`, run `docker compose down -v` first: SQL Server only reads it when the data volume is new.

## Build the Power BI report (the main manual task)

Follow [`docs/powerbi/README.md`](docs/powerbi/README.md). You need:

- [ ] **Power BI Desktop** (free, Windows only). On a Mac, use a Windows VM (Parallels, VMware Fusion or UTM) and set the `SqlServer` parameter to your Mac's IP address and port 1433 instead of `localhost`. Docker publishes port 1433 on all interfaces, so the VM can reach it.
- [ ] Load the six queries, build the model, add the measures and roles, import the theme, and lay out the five pages.
- [ ] Test the roles with Modeling > View as (`west.analyst@example.co.za`, `central.manager@example.co.za`, and an unknown address).
- [ ] Save the file as `loan-portfolio-risk.pbix` somewhere outside the repo, or inside it (`*.pbix` is git-ignored). If you want to share it, attach it to a GitHub release rather than committing it.
- [ ] The theme JSON was written by hand and not imported into Power BI. If Desktop rejects a property, delete that property and re-import; the colours and fonts at the top of the file are the important part.

## Screenshots

- [ ] Capture the PNGs listed in [`docs/screenshots/README.md`](docs/screenshots/README.md) and save them in `docs/screenshots/`.
- [ ] Add the overview screenshot near the top of the README, e.g. `![Portfolio overview](docs/screenshots/01-portfolio-overview.png)`, and the RLS one in the security section.

## Optional

- [ ] **Publish to the Power BI service.** Needs a Power BI Pro or Premium Per User licence (a work or school account; personal email addresses can't sign up). For scheduled refresh from SQL Server on your laptop you'd also need an on-premises data gateway. Assign real users to the "Regional analyst" role and add their UPNs with `EXEC sec.usp_grant_region`. Not needed for the portfolio: screenshots from Desktop are enough.
- [ ] **Kaggle original.** The CSV comes from a public Hugging Face mirror of Kaggle's `wordsforthewise/lending-club` file, pinned by SHA-256. If you'd rather download it from Kaggle yourself, unzip `accepted_2007_to_2018Q4.csv` into `data/raw/`; `make download` will tell you if the checksum differs.
- [ ] **Repository settings on GitHub.** Description: "Credit risk report on 2.26M Lending Club loans: SQL Server stored procedures, row-level security by region, C# loader, Power BI build guide." Topics: `sql-server`, `t-sql`, `row-level-security`, `power-bi`, `dotnet`, `csharp`, `credit-risk`.

## Not verified

- The Power BI files (`.pq`, `.dax`, theme JSON) have not been run in Power BI Desktop; there was no Windows machine available. A unit test checks that every Power Query calls a stored procedure that exists and that the theme is valid JSON, but the DAX itself has only been checked by reading it.
- The GitHub Actions workflow has not run yet (see above).
- I only ran the project on macOS (Intel). The SQL Server image is x86-64 only; on an Apple Silicon Mac, Docker Desktop runs it under Rosetta emulation, which works but is slower.
