using LoanRisk.Loader.Config;

namespace LoanRisk.Loader.Tests.Config;

public class DotEnvTests
{
    [Fact]
    public void Parses_keys_values_comments_quotes_and_export()
    {
        string[] lines =
        [
            "# a comment",
            "",
            "PLAIN=value",
            "QUOTED=\"with spaces\"",
            "SINGLE='x=y'",
            "export EXPORTED=1",
            "not a pair",
            "  PADDED  =  trimmed  ",
        ];

        var values = DotEnv.Parse(lines);

        Assert.Equal("value", values["PLAIN"]);
        Assert.Equal("with spaces", values["QUOTED"]);
        Assert.Equal("x=y", values["SINGLE"]);
        Assert.Equal("1", values["EXPORTED"]);
        Assert.Equal("trimmed", values["PADDED"]);
        Assert.Equal(5, values.Count);
    }

    [Fact]
    public void Later_lines_override_earlier_ones()
    {
        var values = DotEnv.Parse(["KEY=first", "KEY=second"]);

        Assert.Equal("second", values["KEY"]);
    }
}
