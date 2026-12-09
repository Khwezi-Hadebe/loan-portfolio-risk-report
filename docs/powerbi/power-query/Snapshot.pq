// Snapshot: one row with the data's as-of month, shown in the report footer.
let
    Source = Sql.Database(SqlServer, SqlDatabase, [Query = "EXEC rpt.usp_snapshot;"]),
    Typed = Table.TransformColumnTypes(
        Source,
        {{"as_of_month", type date}, {"loans", Int64.Type}, {"built_at_utc", type datetime}}
    )
in
    Typed
