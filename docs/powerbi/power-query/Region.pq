// Region: the four Census regions. The row-level security role filters this table,
// and the filter flows to Geography -> LoanBook and to VintageCurve.
let
    Source = Sql.Database(SqlServer, SqlDatabase, [Query = "EXEC rpt.usp_dim_region;"]),
    Typed = Table.TransformColumnTypes(Source, {{"region_code", type text}, {"region_name", type text}})
in
    Typed
