namespace LabelPrinter.Tests;

/// <summary>Choosing which rows of a list print, and how many of each.</summary>
public class ListPicksTests
{
    [Theory]
    [InlineData("", "0,1,2,3,4,5,6,7,8,9")]
    [InlineData("3", "2")]
    [InlineData("1-3, 8", "0,1,2,7")]
    [InlineData("8-", "7,8,9")]
    [InlineData("-2", "0,1")]
    [InlineData("5 - 6;2 2", "4,5,1")]
    [InlineData("9-20", "8,9")]
    public void Rows_are_read_in_the_order_written(string text, string expected) =>
        Assert.Equal(expected, string.Join(",", ListPicks.ParseRows(text, 10)!));

    [Theory]
    [InlineData("a")]
    [InlineData("0")]
    [InlineData("5-3")]
    [InlineData("11")]
    [InlineData("1-x")]
    public void Rows_that_cannot_be_read_or_lie_outside_the_list_give_null(string text) =>
        Assert.Null(ListPicks.ParseRows(text, 10));

    [Fact]
    public void A_copies_column_says_how_many_of_each_row()
    {
        IReadOnlyDictionary<string, string> Row(string antall) =>
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Navn"] = "x", ["Antall"] = antall };
        var rows = new[] { Row("2"), Row("0"), Row(""), Row("tre") };

        Assert.Equal([0, 0, 2, 3], ListPicks.Plan(rows, [0, 1, 2, 3], "antall", 1));
        Assert.Equal([0, 0, 0, 1, 1, 1], ListPicks.Plan(rows, [0, 1], null, 3));
        Assert.Equal(ListPicks.MaxCopies, ListPicks.CopiesOf(Row("100000"), "Antall", 1));
    }

    [Fact]
    public void A_column_named_for_counts_is_guessed() =>
        Assert.Equal("Antall", ListPicks.GuessCopiesColumn(["Navn", "Antall"]));
}
