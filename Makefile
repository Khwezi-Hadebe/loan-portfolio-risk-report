# Loan Portfolio Risk Report: common commands. Run `make help` for the list.

# Load .env (if present) so docker compose, the loader and sqlcmd share one password.
-include .env
export

LOADER  := dotnet run --project src/LoanRisk.Loader --no-launch-profile --
DB      ?= $(or $(LOANRISK_DATABASE),loan_portfolio_risk_report)
SQLCMD  := docker compose exec -T mssql /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$$MSSQL_SA_PASSWORD" -b

.PHONY: help setup env up down ping config test lint format clean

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

test:  ## Run the unit tests (no database needed)
	dotnet test --project tests/LoanRisk.Loader.Tests

lint:  ## Check formatting and analyzer rules
	dotnet format --verify-no-changes

format:  ## Apply formatting and analyzer fixes
	dotnet format

clean:  ## Remove build output (keeps downloaded data and the database)
	dotnet clean
	rm -rf src/*/bin src/*/obj tests/*/bin tests/*/obj
