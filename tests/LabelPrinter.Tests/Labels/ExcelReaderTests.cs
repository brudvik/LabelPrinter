using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace LabelPrinter.Tests;

/// <summary>Excel workbooks as lists: cells read as Excel shows them, in their columns, from the first sheet.</summary>
public class ExcelReaderTests
{
    private static readonly CultureInfo Norwegian = CultureInfo.GetCultureInfo("nb-NO");

    /// <summary>A workbook with the given sheet XML (rows), shared strings and styles, as Excel lays it out.</summary>
    private static MemoryStream Workbook(string rows, string[] shared, string numFmts = "", string cellXfs = "<xf numFmtId=\"0\"/>")
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Part(string path, string xml)
            {
                using var w = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
                w.Write(xml);
            }
            const string ns = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";
            Part("xl/workbook.xml", $"<workbook {ns} xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">"
                + "<sheets><sheet name=\"Varer\" sheetId=\"1\" r:id=\"rId7\"/></sheets></workbook>");
            Part("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                + "<Relationship Id=\"rId7\" Type=\"worksheet\" Target=\"worksheets/varer.xml\"/></Relationships>");
            Part("xl/sharedStrings.xml", $"<sst {ns}>" + string.Concat(shared.Select(t => $"<si><t>{t}</t></si>")) + "</sst>");
            Part("xl/styles.xml", $"<styleSheet {ns}><numFmts>{numFmts}</numFmts><cellXfs>{cellXfs}</cellXfs></styleSheet>");
            Part("xl/worksheets/varer.xml", $"<worksheet {ns}><sheetData>{rows}</sheetData></worksheet>");
        }
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void Text_numbers_dates_and_percents_read_as_Excel_shows_them()
    {
        using var book = Workbook(
            "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"B1\" t=\"s\"><v>1</v></c><c r=\"C1\" t=\"s\"><v>2</v></c><c r=\"D1\" t=\"s\"><v>3</v></c></row>"
            + "<row r=\"2\"><c r=\"A2\" t=\"s\"><v>4</v></c><c r=\"B2\" s=\"1\"><v>12.5</v></c><c r=\"C2\" s=\"2\"><v>46360</v></c><c r=\"D2\" s=\"3\"><v>0.25</v></c></row>",
            ["Navn", "Pris", "Best før", "Rabatt", "Blåbær"],
            cellXfs: "<xf numFmtId=\"0\"/><xf numFmtId=\"2\"/><xf numFmtId=\"14\"/><xf numFmtId=\"9\"/>");

        var rows = ExcelReader.Read(book, Norwegian);

        Assert.Equal(["Navn", "Pris", "Best før", "Rabatt"], rows[0]);
        Assert.Equal(["Blåbær", "12,50", "04.12.2026", "25 %"], rows[1]);
    }

    [Fact]
    public void Empty_cells_and_rows_keep_the_others_in_their_places()
    {
        using var book = Workbook(
            "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"C1\" t=\"s\"><v>1</v></c></row>"
            + "<row r=\"3\"><c r=\"C3\" t=\"inlineStr\"><is><t>tre</t></is></c></row>",
            ["a", "c"]);

        var rows = ExcelReader.Read(book, Norwegian);

        Assert.Equal(["a", "", "c"], rows[0]);
        Assert.Empty(rows[1]);
        Assert.Equal(["", "", "tre"], rows[2]);
    }

    [Fact]
    public void A_formula_shows_its_result_and_a_custom_format_its_decimals()
    {
        using var book = Workbook(
            "<row r=\"1\"><c r=\"A1\" t=\"str\"><f>A2&amp;\"x\"</f><v>ok</v></c><c r=\"B1\" s=\"1\"><f>1/3</f><v>0.333333333</v></c></row>",
            [], numFmts: "<numFmt numFmtId=\"164\" formatCode=\"#,##0.000 &quot;kr&quot;\"/>",
            cellXfs: "<xf numFmtId=\"0\"/><xf numFmtId=\"164\"/>");

        Assert.Equal(["ok", "0,333"], ExcelReader.Read(book, Norwegian)[0]);
    }

    [Fact]
    public void A_list_is_read_from_a_workbook_by_its_extension()
    {
        string path = Path.Combine(Path.GetTempPath(), $"liste-{Guid.NewGuid():N}.xlsx");
        using (var book = Workbook("<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c></row><row r=\"2\"><c r=\"A2\" t=\"s\"><v>1</v></c></row>", ["navn", "Kari"]))
            File.WriteAllBytes(path, book.ToArray());
        try
        {
            var data = LabelData.Load(path);
            Assert.Equal(["navn"], data.Columns);
            Assert.Equal("Kari", data.Rows[0]["NAVN"]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void An_old_or_broken_file_says_what_is_wrong()
    {
        Assert.Throws<InvalidDataException>(() => LabelData.Load("gammel.xls"));
        Assert.Throws<InvalidDataException>(() => ExcelReader.Read(new MemoryStream("ikke en zip"u8.ToArray())));
        Assert.Equal(27, ExcelReader.ColumnOf("AB12"));
    }

    [Fact]
    public void Excel_day_numbers_are_the_right_dates()
    {
        Assert.Equal(new DateTime(1900, 1, 1), ExcelNumber.FromSerial(1));
        Assert.Equal(new DateTime(1900, 3, 1), ExcelNumber.FromSerial(61));
        Assert.Equal(new DateTime(2026, 12, 4), ExcelNumber.FromSerial(46360));
    }
}
