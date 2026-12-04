using System.Text;

namespace LabelPrinter.Tests;

/// <summary>Reading lists to print from: CSV files as Excel, Sheets and text editors write them.</summary>
public class LabelDataTests
{
    [Fact]
    public void Excel_on_a_Norwegian_PC_semicolons_and_windows_1252()
    {
        // Excel's "CSV (semicolon separated)": ';' between fields (',' is the decimal mark) and Windows-1252.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        byte[] bytes = Encoding.GetEncoding(1252).GetBytes("Navn;Pris\r\nBlåbærsyltetøy;49,90\r\nJordbær;39,50\r\n");

        var data = LabelData.Parse(LabelData.Decode(bytes));

        Assert.Equal(["Navn", "Pris"], data.Columns);
        Assert.Equal(2, data.Rows.Count);
        Assert.Equal("Blåbærsyltetøy", data.Rows[0]["Navn"]);
        Assert.Equal("49,90", data.Rows[0]["Pris"]);
    }

    [Fact]
    public void Utf8_with_byte_order_mark_and_commas()
    {
        byte[] bytes = [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes("name,price\nØl,25\n")];

        var data = LabelData.Parse(LabelData.Decode(bytes));

        Assert.Equal(["name", "price"], data.Columns);   // no BOM glued to the first name
        Assert.Equal("Øl", data.Rows[0]["name"]);
    }

    [Fact]
    public void Quoted_fields_keep_separators_quotes_and_line_breaks()
    {
        var data = LabelData.Parse("name,note\n\"Hansen, Kari\",\"She said \"\"hi\"\"\nand left\"\n");

        Assert.Equal("Hansen, Kari", data.Rows[0]["name"]);
        Assert.Equal("She said \"hi\"\nand left", data.Rows[0]["note"]);
    }

    [Fact]
    public void Tab_separated_text()
    {
        var data = LabelData.Parse("shelf\tcode\nB12\t7038010069307\n");
        Assert.Equal("7038010069307", data.Rows[0]["code"]);
    }

    [Fact]
    public void A_plain_list_is_one_column()
    {
        var data = LabelData.Parse("Navn\nKari\nOla Nordmann\n");

        Assert.Equal(["Navn"], data.Columns);
        Assert.Equal(["Kari", "Ola Nordmann"], data.Rows.Select(r => r["Navn"]));
    }

    [Fact]
    public void Column_names_ignore_case_and_short_rows_get_empty_values()
    {
        var data = LabelData.Parse("Navn;Pris;Hylle\nKari;10\n");

        Assert.Equal("Kari", data.Rows[0]["navn"]);
        Assert.Equal("", data.Rows[0]["Hylle"]);
    }

    [Fact]
    public void Blank_lines_are_skipped()
    {
        var data = LabelData.Parse("a;b\r\n\r\n1;2\r\n;\r\n3;4");   // the last line has no line break
        Assert.Equal(["1", "3"], data.Rows.Select(r => r["a"]));
    }

    [Fact]
    public void Blank_and_repeated_column_names_are_made_usable()
    {
        var data = LabelData.Parse("Navn;;Navn\nA;B;C\n");

        Assert.Equal(["Navn", "column2", "Navn2"], data.Columns);
        Assert.Equal("C", data.Rows[0]["Navn2"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\r\n\r\n")]
    public void An_empty_file_gives_a_clear_error(string text) =>
        Assert.Throws<InvalidDataException>(() => LabelData.Parse(text));
}
