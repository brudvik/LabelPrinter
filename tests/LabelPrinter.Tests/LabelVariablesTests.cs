using System.Globalization;

namespace LabelPrinter.Tests;

/// <summary>Variables such as {dato} and {nr} in label text.</summary>
public class LabelVariablesTests
{
    private static readonly CultureInfo Norwegian = CultureInfo.GetCultureInfo("nb-NO");
    private static readonly DateTime Now = new(2026, 7, 14, 9, 5, 0);

    private static string Expand(string text, int counter = 1) => LabelVariables.Expand(text, Now, counter, Norwegian);

    [Theory]
    [InlineData("{dato}", "14.07.2026")]
    [InlineData("{date}", "14.07.2026")]
    [InlineData("{DATO}", "14.07.2026")]
    [InlineData("Best før {dato+14}", "Best før 28.07.2026")]
    [InlineData("{dato-14}", "30.06.2026")]
    [InlineData("{dato:MMMM yyyy}", "juli 2026")]
    [InlineData("{dato+30:d. MMMM}", "13. august")]
    [InlineData("{tid}", "09:05")]
    [InlineData("{time:HH.mm}", "09.05")]
    public void Dates_and_times(string text, string expected) => Assert.Equal(expected, Expand(text));

    [Theory]
    [InlineData("Nr {nr}", 7, "Nr 7")]
    [InlineData("{counter}", 12, "12")]
    [InlineData("{nr:000}", 7, "007")]
    [InlineData("B12-{nr:0000}", 42, "B12-0042")]
    public void Counter(string text, int counter, string expected) => Assert.Equal(expected, Expand(text, counter));

    [Theory]
    [InlineData("Blåbærsyltetøy")]
    [InlineData("{ukjent}")]             // unknown name
    [InlineData("{nr+1}")]               // offsets are for dates only
    [InlineData("{dato:}")]              // empty format
    [InlineData("{dato")]                // never closed
    [InlineData("a } b")]                // lone closing brace
    [InlineData("{ {dato}")]             // the first brace is plain text...
    public void Anything_not_understood_is_left_as_typed(string text)
    {
        string expected = text == "{ {dato}" ? "{ 14.07.2026" : text; // ...but the variable after it still works
        Assert.Equal(expected, Expand(text));
    }

    [Fact]
    public void Doubled_braces_are_literal_braces() =>
        Assert.Equal("{dato} = 14.07.2026", Expand("{{dato}} = {dato}"));

    [Theory]
    [InlineData("Nr {nr}", true)]
    [InlineData("{counter:000}", true)]
    [InlineData("{dato} {tid}", false)]
    [InlineData("{{nr}}", false)]       // literal text, not a counter
    [InlineData("", false)]
    public void Knows_when_copies_differ(string text, bool expected) =>
        Assert.Equal(expected, LabelVariables.UsesCounter(text));

    [Fact]
    public void Insert_names_follow_the_language()
    {
        Assert.Equal(("dato", "tid", "nr"), LabelVariables.NamesFor("nb"));
        Assert.Equal(("date", "time", "counter"), LabelVariables.NamesFor("en"));
    }
}
