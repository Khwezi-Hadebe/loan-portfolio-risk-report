// LoanBook: the fact table. One row per issue month x term x sub-grade x state x status group,
// about 353,000 rows. All numeric columns are additive; DAX turns them into rates.
let
    Source = Sql.Database(
        SqlServer,
        SqlDatabase,
        [Query = "EXEC rpt.usp_loan_book_for_bi;", CommandTimeout = #duration(0, 0, 10, 0)]
    ),
    Typed = Table.TransformColumnTypes(
        Source,
        {
            {"issue_month", type date},
            {"term_months", Int64.Type},
            {"grade", type text},
            {"sub_grade", type text},
            {"state_code", type text},
            {"status_group", type text},
            {"is_matured", type logical},
            {"loans", Int64.Type},
            {"resolved_loans", Int64.Type},
            {"defaulted_loans", Int64.Type},
            {"funded_amount", Currency.Type},
            {"resolved_funded_amount", Currency.Type},
            {"principal_loss", Currency.Type},
            {"outstanding_principal", Currency.Type},
            {"interest_rate_x_funded", type number}
        }
    ),
    WithTerm = Table.AddColumn(Typed, "term", each Text.From([term_months]) & " months", type text)
in
    WithTerm
