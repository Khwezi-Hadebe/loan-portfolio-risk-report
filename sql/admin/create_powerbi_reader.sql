/*
    create_powerbi_reader.sql
    Creates (or resets) the SQL login Power BI Desktop uses to import the report data.
    It is a member of risk_reader (EXECUTE on rpt) and risk_all_regions (sees every region);
    the Power BI "Regional analyst" role then filters each viewer to their own regions.

    Run with `make powerbi-login`, which passes the password from POWERBI_READER_PASSWORD in .env.
    sqlcmd variables: ReaderPassword, DatabaseName. The password must not contain a single quote.
*/
:on error exit

USE master;
GO
IF SUSER_ID(N'powerbi_reader') IS NULL
    CREATE LOGIN powerbi_reader WITH PASSWORD = N'$(ReaderPassword)', CHECK_POLICY = ON, DEFAULT_DATABASE = [$(DatabaseName)];
ELSE
    ALTER LOGIN powerbi_reader WITH PASSWORD = N'$(ReaderPassword)';
GO

USE [$(DatabaseName)];
GO
IF DATABASE_PRINCIPAL_ID(N'powerbi_reader') IS NULL
    CREATE USER powerbi_reader FOR LOGIN powerbi_reader;
IF IS_ROLEMEMBER(N'risk_reader', N'powerbi_reader') = 0
    ALTER ROLE risk_reader ADD MEMBER powerbi_reader;
IF IS_ROLEMEMBER(N'risk_all_regions', N'powerbi_reader') = 0
    ALTER ROLE risk_all_regions ADD MEMBER powerbi_reader;
GO

PRINT 'powerbi_reader is ready: EXECUTE on rpt, all regions.';
GO
