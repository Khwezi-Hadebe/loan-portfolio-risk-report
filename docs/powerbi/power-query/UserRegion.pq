// UserRegion: which regions each Power BI user (UPN) may see. Hidden in the model and
// protected by its own RLS rule, so a viewer can only ever see their own rows.
let
    Source = Sql.Database(SqlServer, SqlDatabase, [Query = "EXEC rpt.usp_user_region_map;"]),
    Typed = Table.TransformColumnTypes(Source, {{"principal_name", type text}, {"region_code", type text}})
in
    Typed
