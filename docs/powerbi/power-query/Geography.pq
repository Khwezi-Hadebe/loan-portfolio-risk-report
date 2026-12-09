// Geography: one row per US state, with its Census region. Joins to LoanBook on state_code.
let
    Source = Sql.Database(SqlServer, SqlDatabase, [Query = "EXEC rpt.usp_dim_geography;"]),
    Typed = Table.TransformColumnTypes(
        Source,
        {{"state_code", type text}, {"state_name", type text}, {"region_code", type text}, {"region_name", type text}}
    )
in
    Typed
