using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;
using LoanRisk.Loader.Domain;
using static LoanRisk.Loader.Csv.LoanFieldParser;

namespace LoanRisk.Loader.Csv;

/// <summary>Counts what happened while reading, so the loader can report it and the tests can check it.</summary>
internal sealed class CsvReadStats
{
    private const int MaxSamples = 5;
    private readonly List<string> _rejectSamples = [];

    public int LoansRead { get; private set; }
    public int FooterRows { get; private set; }
    public int RejectedRows { get; private set; }
    public IReadOnlyList<string> RejectSamples => _rejectSamples;

    internal void AddLoan() => LoansRead++;

    internal void AddFooter() => FooterRows++;

    internal void AddReject(long csvRow, string reason)
    {
        RejectedRows++;
        if (_rejectSamples.Count < MaxSamples)
        {
            _rejectSamples.Add($"row {csvRow}: {reason}");
        }
    }
}

/// <summary>
/// Streams <see cref="LoanRecord"/>s out of Lending Club's 151-column CSV, reading only the
/// columns the report uses. Memory stays flat however large the file is.
/// </summary>
internal static class LoanCsvReader
{
    /// <summary>Source columns the loader needs. Every one must be in the header.</summary>
    public static readonly string[] RequiredColumns =
    [
        "id", "loan_amnt", "funded_amnt", "term", "int_rate", "installment", "grade", "sub_grade",
        "emp_length", "home_ownership", "annual_inc", "verification_status", "issue_d", "loan_status",
        "purpose", "addr_state", "dti", "fico_range_low", "total_rec_prncp", "recoveries",
        "last_pymnt_d", "out_prncp",
    ];

    /// <param name="maxLoans">Stop after this many loans; 0 reads the whole file.</param>
    public static IEnumerable<LoanRecord> Read(TextReader reader, CsvReadStats stats, int maxLoans = 0)
    {
        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            // The file ends with "Total amount funded..." summary lines that have a single field.
            MissingFieldFound = null,
        };

        using var csv = new CsvReader(reader, config);
        if (!csv.Read() || !csv.ReadHeader())
        {
            throw new InvalidDataException("The CSV file is empty.");
        }

        var missing = RequiredColumns.Except(csv.HeaderRecord!, StringComparer.Ordinal).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidDataException($"The CSV is missing columns: {string.Join(", ", missing)}");
        }

        while (csv.Read())
        {
            string Field(string name) => csv.GetField(name) ?? string.Empty;

            if (IsFooterRow(Field("id"), Field("loan_amnt")))
            {
                stats.AddFooter();
                continue;
            }

            LoanRecord loan;
            try
            {
                loan = ParseRow(Field);
            }
            catch (Exception ex) when (ex is FormatException or OverflowException)
            {
                stats.AddReject(csv.Parser.Row, ex.Message);
                continue;
            }

            stats.AddLoan();
            yield return loan;

            if (maxLoans > 0 && stats.LoansRead >= maxLoans)
            {
                yield break;
            }
        }
    }

    /// <summary>Summary lines have text in the id column and nothing else.</summary>
    public static bool IsFooterRow(string id, string loanAmount) =>
        string.IsNullOrWhiteSpace(loanAmount) && !id.All(char.IsDigit);

    /// <summary>Turns one row (looked up by column name) into a typed loan.</summary>
    public static LoanRecord ParseRow(Func<string, string> field) => new()
    {
        LoanId = ParseWholeNumber(field("id"), "id"),
        LoanAmount = ParseDecimal(field("loan_amnt"), "loan_amnt"),
        FundedAmount = ParseDecimal(field("funded_amnt"), "funded_amnt"),
        TermMonths = ParseTermMonths(field("term")),
        InterestRatePct = ParsePercent(field("int_rate"), "int_rate"),
        Installment = ParseDecimal(field("installment"), "installment"),
        Grade = Required(field("grade"), "grade"),
        SubGrade = Required(field("sub_grade"), "sub_grade"),
        EmploymentYears = ParseEmploymentYears(field("emp_length")),
        HomeOwnership = Optional(field("home_ownership")),
        AnnualIncome = ParseOptionalDecimal(field("annual_inc"), "annual_inc"),
        VerificationStatus = Optional(field("verification_status")),
        IssueMonth = ParseMonth(field("issue_d"), "issue_d"),
        LoanStatus = Required(field("loan_status"), "loan_status"),
        Purpose = Optional(field("purpose")),
        StateCode = Required(field("addr_state"), "addr_state"),
        DebtToIncome = ParseOptionalDecimal(field("dti"), "dti"),
        FicoLow = ParseOptionalWholeNumber(field("fico_range_low"), "fico_range_low"),
        TotalReceivedPrincipal = ParseDecimal(field("total_rec_prncp"), "total_rec_prncp"),
        Recoveries = ParseDecimal(field("recoveries"), "recoveries"),
        LastPaymentMonth = ParseOptionalMonth(field("last_pymnt_d"), "last_pymnt_d"),
        OutstandingPrincipal = ParseDecimal(field("out_prncp"), "out_prncp"),
    };
}
