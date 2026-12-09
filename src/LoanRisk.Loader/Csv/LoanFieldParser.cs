using System.Globalization;

namespace LoanRisk.Loader.Csv;

/// <summary>
/// Parses Lending Club's text formats. Each method throws <see cref="FormatException"/>
/// with the offending value, so a rejected row can be explained in one line.
/// </summary>
internal static class LoanFieldParser
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>" 36 months" -> 36.</summary>
    public static int ParseTermMonths(string value)
    {
        var text = value.Trim();
        if (text.EndsWith("months", StringComparison.OrdinalIgnoreCase))
        {
            text = text[..^"months".Length].Trim();
        }

        return int.TryParse(text, NumberStyles.None, Invariant, out var months) && months > 0
            ? months
            : throw new FormatException($"term '{value}' is not like ' 36 months'");
    }

    /// <summary>"13.99" or " 13.99%" -> 13.99 (percent).</summary>
    public static decimal ParsePercent(string value, string field) =>
        ParseDecimal(value.Trim().TrimEnd('%'), field);

    /// <summary>"Dec-2015" -> 2015-12-01.</summary>
    public static DateOnly ParseMonth(string value, string field) =>
        DateOnly.TryParseExact(value.Trim(), "MMM-yyyy", Invariant, DateTimeStyles.None, out var month)
            ? month
            : throw new FormatException($"{field} '{value}' is not a month like 'Dec-2015'");

    public static DateOnly? ParseOptionalMonth(string value, string field) =>
        string.IsNullOrWhiteSpace(value) ? null : ParseMonth(value, field);

    /// <summary>"&lt; 1 year" -> 0, "10+ years" -> 10, "3 years" -> 3, blank or "n/a" -> null.</summary>
    public static int? ParseEmploymentYears(string value)
    {
        var text = value.Trim();
        if (text.Length == 0 || text.Equals("n/a", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (text.StartsWith('<'))
        {
            return 0;
        }

        var digits = new string([.. text.TakeWhile(char.IsDigit)]);
        return int.TryParse(digits, NumberStyles.None, Invariant, out var years)
            ? years
            : throw new FormatException($"emp_length '{value}' is not like '3 years'");
    }

    public static decimal ParseDecimal(string value, string field) =>
        decimal.TryParse(value.Trim(), NumberStyles.Float, Invariant, out var number)
            ? number
            : throw new FormatException($"{field} '{value}' is not a number");

    public static decimal? ParseOptionalDecimal(string value, string field) =>
        string.IsNullOrWhiteSpace(value) ? null : ParseDecimal(value, field);

    /// <summary>"675.0" -> 675. Lending Club writes whole numbers with a trailing ".0".</summary>
    public static long ParseWholeNumber(string value, string field)
    {
        var number = ParseDecimal(value, field);
        return number == decimal.Truncate(number)
            ? (long)number
            : throw new FormatException($"{field} '{value}' is not a whole number");
    }

    public static int? ParseOptionalWholeNumber(string value, string field) =>
        string.IsNullOrWhiteSpace(value) ? null : checked((int)ParseWholeNumber(value, field));

    public static string Required(string value, string field) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new FormatException($"{field} is empty")
            : value.Trim();

    public static string? Optional(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
