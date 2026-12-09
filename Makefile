# Loan Portfolio Risk Report: common commands. Run `make help` for the list.

# The loader and docker compose both read .env themselves, so the Makefile does not
# include it (make would treat a "#" inside a password as the start of a comment).

LOADER := dotnet run --project src/LoanRisk.Loader --no-launch-profile --
DB     ?= loan_portfolio_risk_report
# sqlcmd inside the SQL Server container, using the container's own sa password variable.
SQLCMD := docker compose exec -T mssql sh -c '/opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$$MSSQL_SA_PASSWORD" -b -W -d $(DB) "$$@"' sqlcmd

.PHONY: help setup env up down ping config download deploy load build findings powerbi-login sql test test-integration test-all lint format clean

help:  ## Show this help
	@grep -E '^[a-z-]+:.*## ' $(MAKEFILE_LIST) | awk 'BEGIN {FS = ":.*## "}; {printf "  %-16s %s\n", $$1, $$2}'

env:  ## Create .env from .env.example if it does not exist yet
	@test -f .env || (cp .env.example .env && echo "Created .env; change MSSQL_SA_PASSWORD before going further.")

setup: env  ## Restore NuGet packages and build the solution
	dotnet restore
	dotnet build --no-restore

up:  ## Start SQL Server 2022 in Docker and wait until it is healthy
	docker compose up -d --wait

down:  ## Stop SQL Server (data is kept in the Docker volume)
	docker compose down

ping:  ## Check the loader can reach SQL Server
	$(LOADER) ping

config:  ## Show the resolved loader settings (password masked)
	$(LOADER) config

download:  ## Download the Lending Club CSV (1.6 GB) into data/raw and verify its SHA-256
	$(LOADER) download

deploy:  ## Create the database and run sql/deploy/*.sql (safe to re-run)
	$(LOADER) deploy

load:  ## Bulk-load the CSV into stg.loan and build dw.loan (set LOANRISK_MAX_ROWS for a quick run)
	$(LOADER) load

build:  ## Rebuild dw.loan from stg.loan (after changing the ETL procedure)
	$(LOADER) build

findings:  ## Print the README numbers (runs sql/analysis/findings.sql)
	$(SQLCMD) -i /sql/analysis/findings.sql

powerbi-login:  ## Create the powerbi_reader SQL login (password: POWERBI_READER_PASSWORD in .env)
	@pw=$$(grep -E '^POWERBI_READER_PASSWORD=' .env | cut -d= -f2-); \
	test -n "$$pw" || { echo "Set POWERBI_READER_PASSWORD in .env first."; exit 1; }; \
	$(SQLCMD) -v ReaderPassword="$$pw" DatabaseName="$(DB)" -i /sql/admin/create_powerbi_reader.sql

sql:  ## Run a query, e.g. make sql Q="SELECT COUNT(*) FROM stg.loan"
	$(SQLCMD) -Q "$(Q)"

test:  ## Run the unit tests (no database needed)
	dotnet test --project tests/LoanRisk.Loader.Tests

test-integration:  ## Run the SQL Server tests (needs `make up`; uses a throwaway test database)
	dotnet test --project tests/LoanRisk.IntegrationTests

test-all: test test-integration  ## Run unit and integration tests

lint:  ## Check formatting and analyzer rules
	dotnet format --verify-no-changes

format:  ## Apply formatting and analyzer fixes
	dotnet format

clean:  ## Remove build output (keeps downloaded data and the database)
	dotnet clean
	rm -rf src/*/bin src/*/obj tests/*/bin tests/*/obj
