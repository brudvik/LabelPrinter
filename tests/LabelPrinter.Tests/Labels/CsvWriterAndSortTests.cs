using System.Globalization;

namespace LabelPrinter.Tests;

/// <summary>A list written as CSV reads back the same; a column sorts as a person expects.</summary>
public class CsvWriterAndSortTests
{
    private static readonly CultureInfo Nb = CultureInfo.GetCultureInfo("nb-NO");

    [Fact]
    public void Written_csv_reads_back_the_same_also_with_separators_quotes_and_line_breaks()
    {
        string[] columns = ["Produkt", "Merknad"];
        string[][] rows = [["Blåbær", "Sukret; lite"], ["Jordbær", "Sier \"mmm\""], ["Multe", "Linje 1\nLinje 2"], ["Rips", " mellomrom "]];
        var data = LabelData.Parse(CsvWriter.ToText(columns, rows));
        Assert.Equal(columns, data.Columns);
        Assert.Equal(rows.Select(r => r[1]), data.Rows.Select(r => r["Merknad"]));
    }

    [Fact]
    public void Csv_starts_with_the_columns_and_uses_semicolons() =>
        Assert.Equal("A;B\r\n1;2\r\n", CsvWriter.ToText(["A", "B"], [["1", "2"]]));

    [Theory]
    [InlineData("9,90", "49,90")]
    [InlineData("kr 9,90", "kr 49,90")]
    [InlineData("24.12.2026", "01.02.2027")]
    [InlineData("Zebra", "Ærfugl")]
    [InlineData("eple", "Pære")]
    public void The_first_sorts_before_the_second(string first, string second)
    {
        Assert.True(ListSort.Compare(first, second, Nb) < 0);
        Assert.True(ListSort.Compare(first, second, Nb, descending: true) > 0);
    }

    [Fact]
    public void Blank_cells_sort_last_both_ways()
    {
        Assert.True(ListSort.Compare("", "Blåbær", Nb) > 0);
        Assert.True(ListSort.Compare("", "Blåbær", Nb, descending: true) > 0);
        Assert.Equal(0, ListSort.Compare(" ", "", Nb));
    }
}
