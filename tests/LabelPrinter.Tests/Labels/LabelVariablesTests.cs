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

    private static readonly Dictionary<string, string> Row = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Navn"] = "Blåbærsyltetøy",
        ["Best før"] = "1. mars",
        ["date"] = "fra lista",
        ["notat"] = "{counter}",
    };

    private static string ExpandRow(string text) => LabelVariables.Expand(text, Now, 1, Norwegian, Row);

    [Theory]
    [InlineData("{date+2w}", "28.07.2026")]
    [InlineData("{date+1m}", "14.08.2026")]
    [InlineData("{date-1M}", "14.06.2026")]                  // units in either case
    [InlineData("{date+1y:yyyy}", "2027")]
    [InlineData("{date + 3 d}", "17.07.2026")]
    [InlineData("{week}", "29")]                             // 14 July 2026 is in ISO week 29
    [InlineData("{week+1:00}", "30")]
    [InlineData("A-{counter:0000}", "A-0001")]
    [InlineData("{date+1x}", "{date+1x}")]                   // not a unit: left as typed
    [InlineData("{time+1}", "{time+1}")]                     // only dates and weeks move
    [InlineData("{date+200y}", "{date+200y}")]
    public void Weeks_months_years_and_week_numbers(string text, string expected) => Assert.Equal(expected, Expand(text));

    [Fact]
    public void A_month_on_from_the_end_of_a_month_is_its_last_day() =>
        Assert.Equal("28.02.2027", LabelVariables.Expand("{date+1m}", new DateTime(2027, 1, 31), 1, Norwegian));

    [Theory]
    [InlineData("{Navn}", "Blåbærsyltetøy")]
    [InlineData("{navn}", "Blåbærsyltetøy")]                 // case ignored
    [InlineData("Best før {Best før}", "Best før 1. mars")]   // names may have spaces
    [InlineData("{ Navn }", "Blåbærsyltetøy")]
    public void List_columns_are_variables(string text, string expected) => Assert.Equal(expected, ExpandRow(text));

    [Fact]
    public void A_column_wins_over_a_built_in_variable() => Assert.Equal("fra lista", ExpandRow("{date}"));

    [Fact]
    public void Values_are_not_filled_in_again() => Assert.Equal("{counter}", ExpandRow("{notat}"));

    [Fact]
    public void Built_in_variables_still_work_next_to_columns() =>
        Assert.Equal("Blåbærsyltetøy 14.07.2026", ExpandRow("{Navn} {time:dd.MM.yyyy}"));
}
