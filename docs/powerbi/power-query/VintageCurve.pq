// VintageCurve: cumulative defaults by term, vintage year, region and months on book.
// Carries region_code so the Power BI region role filters it like everything else.
let
    Source = Sql.Database(SqlServer, SqlDatabase, [Query = "EXEC rpt.usp_vintage_curve_for_bi @max_months_on_book = 60;"]),
    Typed = Table.TransformColumnTypes(
        Source,
        {
            {"term_months", Int64.Type},
            {"vintage_year", Int64.Type},
            {"region_code", type text},
            {"months_on_book", Int64.Type},
            {"loans", Int64.Type},
            {"cumulative_defaults", Int64.Type}
        }
    ),
    WithLabels = Table.AddColumn(Typed, "vintage", each Text.From([vintage_year]), type text)
in
    WithLabels
