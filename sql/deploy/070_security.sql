/*
    070_security.sql
    Row-level security by region.

    Who sees what:
      - members of risk_all_regions (and db_owner) see every loan;
      - everyone else sees only loans in the regions listed against their name in sec.region_access;
      - someone with no rows in sec.region_access sees nothing (fail closed).

    sec.region_access holds two kinds of principal name:
      - database user names, used by the SQL Server security policy (USER_NAME());
      - user principal names (UPNs, e.g. west.analyst@example.co.za), used by the matching
        Power BI role (USERPRINCIPALNAME()). One table, so both layers apply the same rules.

    Report users only get EXECUTE on the rpt schema (role risk_reader). They cannot SELECT
    dw.loan directly; the procedures reach it through ownership chaining, and the filter
    predicate still applies because RLS always evaluates as the calling user.
*/
IF SCHEMA_ID(N'sec') IS NULL EXEC (N'CREATE SCHEMA sec AUTHORIZATION dbo;');
GO

-- The policy binds the predicate function, so drop it before (re)creating the function.
DROP SECURITY POLICY IF EXISTS sec.region_policy;
GO

IF OBJECT_ID(N'sec.region_access', N'U') IS NULL
    CREATE TABLE sec.region_access
    (
        principal_name nvarchar(256) NOT NULL,
        region_code    varchar(2)    NOT NULL CONSTRAINT fk_region_access_region REFERENCES ref.region (region_code),
        granted_at_utc datetime2(0)  NOT NULL CONSTRAINT df_region_access_granted_at DEFAULT (SYSUTCDATETIME()),
        granted_by     sysname       NOT NULL CONSTRAINT df_region_access_granted_by DEFAULT (SUSER_SNAME()),
        CONSTRAINT pk_region_access PRIMARY KEY (principal_name, region_code)
    );
GO

CREATE OR ALTER FUNCTION sec.fn_region_filter (@region_code varchar(2))
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN
    SELECT is_allowed = 1
    WHERE IS_MEMBER(N'db_owner') = 1
       OR IS_MEMBER(N'risk_all_regions') = 1
       OR EXISTS
          (
              SELECT 1
              FROM sec.region_access AS a
              WHERE a.region_code = @region_code
                AND a.principal_name = USER_NAME()
          );
GO

CREATE SECURITY POLICY sec.region_policy
    ADD FILTER PREDICATE sec.fn_region_filter(region_code) ON dw.loan
    WITH (STATE = ON, SCHEMABINDING = ON);
GO

-- Roles ---------------------------------------------------------------------------------
IF DATABASE_PRINCIPAL_ID(N'risk_reader') IS NULL CREATE ROLE risk_reader AUTHORIZATION dbo;
IF DATABASE_PRINCIPAL_ID(N'risk_all_regions') IS NULL CREATE ROLE risk_all_regions AUTHORIZATION dbo;
GO

GRANT EXECUTE ON SCHEMA::rpt TO risk_reader;
GO

-- Demo users (no login: used with EXECUTE AS to show and test the policy) ---------------
DECLARE @users TABLE (user_name sysname NOT NULL, all_regions bit NOT NULL);
INSERT @users VALUES
    (N'analyst_northeast', 0), (N'analyst_midwest', 0), (N'analyst_south', 0),
    (N'analyst_west', 0), (N'no_access_user', 0), (N'head_of_credit', 1);

DECLARE @name sysname, @all bit, @sql nvarchar(max);
DECLARE user_cursor CURSOR LOCAL FAST_FORWARD FOR SELECT user_name, all_regions FROM @users;
OPEN user_cursor;
FETCH NEXT FROM user_cursor INTO @name, @all;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF DATABASE_PRINCIPAL_ID(@name) IS NULL
    BEGIN
        SET @sql = N'CREATE USER ' + QUOTENAME(@name) + N' WITHOUT LOGIN;';
        EXEC sys.sp_executesql @sql;
    END;

    IF IS_ROLEMEMBER(N'risk_reader', @name) = 0
    BEGIN
        SET @sql = N'ALTER ROLE risk_reader ADD MEMBER ' + QUOTENAME(@name) + N';';
        EXEC sys.sp_executesql @sql;
    END;

    IF @all = 1 AND IS_ROLEMEMBER(N'risk_all_regions', @name) = 0
    BEGIN
        SET @sql = N'ALTER ROLE risk_all_regions ADD MEMBER ' + QUOTENAME(@name) + N';';
        EXEC sys.sp_executesql @sql;
    END;

    FETCH NEXT FROM user_cursor INTO @name, @all;
END;
CLOSE user_cursor;
DEALLOCATE user_cursor;
GO

-- Seed access. Only adds missing rows, so grants made later by an admin survive a redeploy.
INSERT sec.region_access (principal_name, region_code)
SELECT seed.principal_name, seed.region_code
FROM (VALUES
    (N'analyst_northeast', 'NE'),
    (N'analyst_midwest',   'MW'),
    (N'analyst_south',     'S'),
    (N'analyst_west',      'W'),
    -- Example Power BI identities (UPNs). Replace with real accounts in a real tenant.
    (N'northeast.analyst@example.co.za', 'NE'),
    (N'midwest.analyst@example.co.za',   'MW'),
    (N'south.analyst@example.co.za',     'S'),
    (N'west.analyst@example.co.za',      'W'),
    (N'central.manager@example.co.za',   'MW'),
    (N'central.manager@example.co.za',   'S')
) AS seed (principal_name, region_code)
WHERE NOT EXISTS
(
    SELECT 1 FROM sec.region_access AS a
    WHERE a.principal_name = seed.principal_name AND a.region_code = seed.region_code
);
GO

-- Access management ---------------------------------------------------------------------
CREATE OR ALTER PROCEDURE sec.usp_grant_region
    @principal_name nvarchar(256),
    @region_code    varchar(2)
AS
BEGIN
    SET NOCOUNT ON;

    IF NULLIF(LTRIM(RTRIM(@principal_name)), N'') IS NULL
        THROW 50300, N'@principal_name is required.', 1;
    IF NOT EXISTS (SELECT 1 FROM ref.region WHERE region_code = @region_code)
        THROW 50301, N'@region_code must be one of the codes in ref.region (NE, MW, S, W).', 1;

    IF NOT EXISTS (SELECT 1 FROM sec.region_access WHERE principal_name = @principal_name AND region_code = @region_code)
        INSERT sec.region_access (principal_name, region_code) VALUES (@principal_name, @region_code);
END;
GO

CREATE OR ALTER PROCEDURE sec.usp_revoke_region
    @principal_name nvarchar(256),
    @region_code    varchar(2)
AS
BEGIN
    SET NOCOUNT ON;

    DELETE sec.region_access WHERE principal_name = @principal_name AND region_code = @region_code;
END;
GO

-- Lets any report user check what they can see (also used by the tests).
CREATE OR ALTER PROCEDURE rpt.usp_my_access
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        user_name   = USER_NAME(),
        all_regions = CAST(IIF(IS_MEMBER(N'db_owner') = 1 OR IS_MEMBER(N'risk_all_regions') = 1, 1, 0) AS bit),
        regions     = (SELECT STRING_AGG(a.region_code, ',') WITHIN GROUP (ORDER BY a.region_code)
                       FROM sec.region_access AS a
                       WHERE a.principal_name = USER_NAME());
END;
GO
