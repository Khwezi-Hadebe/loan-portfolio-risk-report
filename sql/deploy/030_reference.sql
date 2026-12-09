/*
    030_reference.sql
    Small lookup tables that hold the business rules, so they are data rather than
    CASE expressions scattered through procedures:
      ref.region       the four US Census regions (the unit of row-level security)
      ref.us_state     every state Lending Club lends in, with its region
      ref.loan_status  how each Lending Club status counts for risk reporting
*/
IF SCHEMA_ID(N'ref') IS NULL EXEC (N'CREATE SCHEMA ref AUTHORIZATION dbo;');
IF SCHEMA_ID(N'dw')  IS NULL EXEC (N'CREATE SCHEMA dw  AUTHORIZATION dbo;');
IF SCHEMA_ID(N'rpt') IS NULL EXEC (N'CREATE SCHEMA rpt AUTHORIZATION dbo;');
GO

IF OBJECT_ID(N'ref.region', N'U') IS NULL
    CREATE TABLE ref.region
    (
        region_code varchar(2)   NOT NULL CONSTRAINT pk_region PRIMARY KEY,
        region_name nvarchar(20) NOT NULL CONSTRAINT uq_region_name UNIQUE
    );
GO

IF OBJECT_ID(N'ref.us_state', N'U') IS NULL
    CREATE TABLE ref.us_state
    (
        state_code  char(2)      NOT NULL CONSTRAINT pk_us_state PRIMARY KEY,
        state_name  nvarchar(30) NOT NULL,
        region_code varchar(2)   NOT NULL CONSTRAINT fk_us_state_region REFERENCES ref.region (region_code)
    );
GO

IF OBJECT_ID(N'ref.loan_status', N'U') IS NULL
    CREATE TABLE ref.loan_status
    (
        loan_status  varchar(60) NOT NULL CONSTRAINT pk_loan_status PRIMARY KEY,
        status_group varchar(20) NOT NULL
            CONSTRAINT ck_loan_status_group CHECK (status_group IN ('Paid off', 'Defaulted', 'Late 31-120', 'Performing')),
        -- Defaulted: charged off, or 121+ days late (Lending Club's "Default").
        is_default   bit         NOT NULL,
        -- Resolved: the outcome is known (paid off or defaulted). Default rates use resolved loans.
        is_resolved  bit         NOT NULL,
        CONSTRAINT ck_loan_status_default_is_resolved CHECK (is_default = 0 OR is_resolved = 1)
    );
GO

MERGE ref.region AS target
USING (VALUES
    ('NE', N'Northeast'),
    ('MW', N'Midwest'),
    ('S',  N'South'),
    ('W',  N'West')
) AS source (region_code, region_name)
ON target.region_code = source.region_code
WHEN MATCHED AND target.region_name <> source.region_name THEN
    UPDATE SET region_name = source.region_name
WHEN NOT MATCHED BY TARGET THEN
    INSERT (region_code, region_name) VALUES (source.region_code, source.region_name);
GO

-- US Census Bureau regions. DC is counted in the South, as the Census Bureau does.
MERGE ref.us_state AS target
USING (VALUES
    ('CT', N'Connecticut', 'NE'), ('ME', N'Maine', 'NE'), ('MA', N'Massachusetts', 'NE'),
    ('NH', N'New Hampshire', 'NE'), ('RI', N'Rhode Island', 'NE'), ('VT', N'Vermont', 'NE'),
    ('NJ', N'New Jersey', 'NE'), ('NY', N'New York', 'NE'), ('PA', N'Pennsylvania', 'NE'),
    ('IL', N'Illinois', 'MW'), ('IN', N'Indiana', 'MW'), ('MI', N'Michigan', 'MW'),
    ('OH', N'Ohio', 'MW'), ('WI', N'Wisconsin', 'MW'), ('IA', N'Iowa', 'MW'),
    ('KS', N'Kansas', 'MW'), ('MN', N'Minnesota', 'MW'), ('MO', N'Missouri', 'MW'),
    ('NE', N'Nebraska', 'MW'), ('ND', N'North Dakota', 'MW'), ('SD', N'South Dakota', 'MW'),
    ('DE', N'Delaware', 'S'), ('DC', N'District of Columbia', 'S'), ('FL', N'Florida', 'S'),
    ('GA', N'Georgia', 'S'), ('MD', N'Maryland', 'S'), ('NC', N'North Carolina', 'S'),
    ('SC', N'South Carolina', 'S'), ('VA', N'Virginia', 'S'), ('WV', N'West Virginia', 'S'),
    ('AL', N'Alabama', 'S'), ('KY', N'Kentucky', 'S'), ('MS', N'Mississippi', 'S'),
    ('TN', N'Tennessee', 'S'), ('AR', N'Arkansas', 'S'), ('LA', N'Louisiana', 'S'),
    ('OK', N'Oklahoma', 'S'), ('TX', N'Texas', 'S'),
    ('AZ', N'Arizona', 'W'), ('CO', N'Colorado', 'W'), ('ID', N'Idaho', 'W'),
    ('MT', N'Montana', 'W'), ('NV', N'Nevada', 'W'), ('NM', N'New Mexico', 'W'),
    ('UT', N'Utah', 'W'), ('WY', N'Wyoming', 'W'), ('AK', N'Alaska', 'W'),
    ('CA', N'California', 'W'), ('HI', N'Hawaii', 'W'), ('OR', N'Oregon', 'W'),
    ('WA', N'Washington', 'W')
) AS source (state_code, state_name, region_code)
ON target.state_code = source.state_code
WHEN MATCHED AND (target.state_name <> source.state_name OR target.region_code <> source.region_code) THEN
    UPDATE SET state_name = source.state_name, region_code = source.region_code
WHEN NOT MATCHED BY TARGET THEN
    INSERT (state_code, state_name, region_code) VALUES (source.state_code, source.state_name, source.region_code);
GO

-- "Does not meet the credit policy" loans (2007 to 2010) are mapped to their underlying outcome.
MERGE ref.loan_status AS target
USING (VALUES
    ('Fully Paid',                                          'Paid off',    0, 1),
    ('Does not meet the credit policy. Status:Fully Paid',  'Paid off',    0, 1),
    ('Charged Off',                                         'Defaulted',   1, 1),
    ('Does not meet the credit policy. Status:Charged Off', 'Defaulted',   1, 1),
    ('Default',                                             'Defaulted',   1, 1),
    ('Late (31-120 days)',                                  'Late 31-120', 0, 0),
    ('Late (16-30 days)',                                   'Performing',  0, 0),
    ('In Grace Period',                                     'Performing',  0, 0),
    ('Current',                                             'Performing',  0, 0)
) AS source (loan_status, status_group, is_default, is_resolved)
ON target.loan_status = source.loan_status
WHEN MATCHED THEN
    UPDATE SET status_group = source.status_group, is_default = source.is_default, is_resolved = source.is_resolved
WHEN NOT MATCHED BY TARGET THEN
    INSERT (loan_status, status_group, is_default, is_resolved)
    VALUES (source.loan_status, source.status_group, source.is_default, source.is_resolved);
GO
