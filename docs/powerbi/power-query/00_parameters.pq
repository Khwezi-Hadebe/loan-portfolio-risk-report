// Two Power Query parameters (Home > Manage Parameters > New Parameter), type Text.
// Create them first: every query below refers to them.

// SqlServer  (Text, Required)
"localhost,1433" meta [IsParameterQuery = true, Type = "Text", IsParameterQueryRequired = true]

// SqlDatabase  (Text, Required)
"loan_portfolio_risk_report" meta [IsParameterQuery = true, Type = "Text", IsParameterQueryRequired = true]
