using System.Globalization;

namespace LabelPrinter.Tests;

/// <summary>Variables such as {date} and {counter} in label text.</summary>
public class LabelVariablesTests
{
    private static readonly CultureInfo Norwegian = CultureInfo.GetCultureInfo("nb-NO");
    private static readonly DateTime Now = new(2026, 7, 14, 9, 5, 0);

    private static string Expand(string text, int counter = 1) => LabelVariables.Expand(text, Now, counter, Norwegian);

    [Theory]
    [InlineData("{date}", "14.07.2026")]
    [InlineData("{DATE}", "14.07.2026")]
    [InlineData("Best før {date+14}", "Best før 28.07.2026")]
    [InlineData("{date-14}", "30.06.2026")]
    [InlineData("{date:MMMM yyyy}", "juli 2026")]          // written the Norwegian way
    [InlineData("{date+30:d. MMMM}", "13. august")]
    [InlineData("{time}", "09:05")]
    [InlineData("{time:HH.mm}", "09.05")]
    public void Dates_and_times(string text, string expected) => Assert.Equal(expected, Expand(text));

    [Theory]
    [InlineData("Nr {counter}", 7, "Nr 7")]
    [InlineData("{counter:000}", 7, "007")]
    [InlineData("B12-{counter:0000}", 42, "B12-0042")]
    public void Counter(string text, int counter, string expected) => Assert.Equal(expected, Expand(text, counter));

    [Theory]
    [InlineData("Blåbærsyltetøy")]
    [InlineData("{unknown}")]            // unknown name
    [InlineData("{dato}")]               // names are English only
    [InlineData("{counter+1}")]          // offsets are for dates only
    [InlineData("{date:}")]              // empty format
    [InlineData("{date")]                // never closed
    [InlineData("a } b")]                // lone closing brace
    [InlineData("{ {date}")]             // the first brace is plain text...
    public void Anything_not_understood_is_left_as_typed(string text)
    {
        string expected = text == "{ {date}" ? "{ 14.07.2026" : text; // ...but the variable after it still works
        Assert.Equal(expected, Expand(text));
    }

    [Fact]
    public void Doubled_braces_are_literal_braces() =>
        Assert.Equal("{date} = 14.07.2026", Expand("{{date}} = {date}"));

    [Theory]
    [InlineData("Nr {counter}", true)]
    [InlineData("{counter:000}", true)]
    [InlineData("{date} {time}", false)]
    [InlineData("{{counter}}", false)]  // literal text, not a counter
    [InlineData("", false)]
    public void Knows_when_copies_differ(string text, bool expected) =>
        Assert.Equal(expected, LabelVariables.UsesCounter(text));
}
