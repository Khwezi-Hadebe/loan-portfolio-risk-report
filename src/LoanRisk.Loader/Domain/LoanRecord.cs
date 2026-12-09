namespace LoanRisk.Loader.Domain;

/// <summary>
/// One Lending Club loan with the columns the risk report needs, already typed.
/// Business rules (what counts as a default, which region a state is in) live in SQL,
/// so this type only carries cleaned source values.
/// </summary>
internal sealed record LoanRecord
{
    public required long LoanId { get; init; }
    public required decimal LoanAmount { get; init; }
    public required decimal FundedAmount { get; init; }
    public required int TermMonths { get; init; }

    /// <summary>Annual interest rate in percent, e.g. 13.99.</summary>
    public required decimal InterestRatePct { get; init; }

    public required decimal Installment { get; init; }
    public required string Grade { get; init; }
    public required string SubGrade { get; init; }

    /// <summary>0 means "less than one year", 10 means "10 or more years", null means not given.</summary>
    public int? EmploymentYears { get; init; }

    public string? HomeOwnership { get; init; }
    public decimal? AnnualIncome { get; init; }
    public string? VerificationStatus { get; init; }

    /// <summary>First day of the month the loan was issued (the vintage).</summary>
    public required DateOnly IssueMonth { get; init; }

    public required string LoanStatus { get; init; }
    public string? Purpose { get; init; }
    public required string StateCode { get; init; }
    public decimal? DebtToIncome { get; init; }
    public int? FicoLow { get; init; }
    public required decimal TotalReceivedPrincipal { get; init; }
    public required decimal Recoveries { get; init; }
    public DateOnly? LastPaymentMonth { get; init; }
    public required decimal OutstandingPrincipal { get; init; }
}
