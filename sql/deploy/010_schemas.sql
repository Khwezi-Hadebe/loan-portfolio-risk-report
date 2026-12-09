/*
    010_schemas.sql
    One schema per layer, so permissions can be granted per layer:
      stg  raw-but-typed rows straight from the CSV (loaded by the C# loader)
      etl  load log and the procedures that build the warehouse
*/
IF SCHEMA_ID(N'stg') IS NULL EXEC (N'CREATE SCHEMA stg AUTHORIZATION dbo;');
IF SCHEMA_ID(N'etl') IS NULL EXEC (N'CREATE SCHEMA etl AUTHORIZATION dbo;');
GO
