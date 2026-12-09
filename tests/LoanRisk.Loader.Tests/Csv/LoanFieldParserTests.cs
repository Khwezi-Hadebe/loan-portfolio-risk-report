using LoanRisk.Loader.Csv;

namespace LoanRisk.Loader.Tests.Csv;

public class LoanFieldParserTests
{
    [Theory]
    [InlineData(" 36 months", 36)]
    [InlineData(" 60 months", 60)]
    [InlineData("36", 36)]
    public void Term_is_read_as_months(string value, int expected) =>
        Assert.Equal(expected, LoanFieldParser.ParseTermMonths(value));

    [Theory]
    [InlineData("")]
    [InlineData("three years")]
    [InlineData("0 months")]
    public void Bad_terms_are_rejected(string value) =>
        Assert.Throws<FormatException>(() => LoanFieldParser.ParseTermMonths(value));

    [Theory]
    [InlineData("13.99", 13.99)]
    [InlineData(" 13.99%", 13.99)]
    [InlineData("6", 6)]
    public void Percent_accepts_both_lending_club_formats(string value, double expected) =>
        Assert.Equal((decimal)expected, LoanFieldParser.ParsePercent(value, "int_rate"));

    [Fact]
    public void Month_becomes_the_first_day_of_that_month() =>
        Assert.Equal(new DateOnly(2015, 12, 1), LoanFieldParser.ParseMonth("Dec-2015", "issue_d"));

    [Fact]
    public void Bad_month_message_names_the_field_and_value()
    {
        var ex = Assert.Throws<FormatException>(() => LoanFieldParser.ParseMonth("2015-12", "issue_d"));

        Assert.Contains("issue_d '2015-12'", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Blank_optional_month_is_null() =>
        Assert.Null(LoanFieldParser.ParseOptionalMonth(" ", "last_pymnt_d"));

    [Theory]
    [InlineData("< 1 year", 0)]
    [InlineData("1 year", 1)]
    [InlineData("7 years", 7)]
    [InlineData("10+ years", 10)]
    [InlineData("", null)]
    [InlineData("n/a", null)]
    public void Employment_length_maps_to_whole_years(string value, int? expected) =>
        Assert.Equal(expected, LoanFieldParser.ParseEmploymentYears(value));

    [Fact]
    public void Whole_numbers_with_trailing_zero_decimal_are_accepted() =>
        Assert.Equal(675, LoanFieldParser.ParseWholeNumber("675.0", "fico_range_low"));

    [Fact]
    public void Fractional_whole_numbers_are_rejected() =>
        Assert.Throws<FormatException>(() => LoanFieldParser.ParseWholeNumber("675.5", "fico_range_low"));

    [Fact]
    public void Required_text_must_not_be_blank() =>
        Assert.Throws<FormatException>(() => LoanFieldParser.Required("  ", "grade"));
}
