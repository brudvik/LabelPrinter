using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;

namespace LabelPrinter;

/// <summary>
/// Reads the first sheet of an Excel workbook (.xlsx) as rows of text, so a list can be printed from the
/// file people keep their lists in, without saving it as CSV first. An .xlsx file is a zip of XML parts:
/// the workbook names its sheets, each sheet holds its cells, and text kept once for the whole book lives
/// in the shared strings. Each cell is shown as Excel shows it, as far as that matters on a label: dates
/// as dates (in the user's way), numbers with the decimals their format asks for, formulas as their last
/// result. Empty cells between filled ones are kept, so the columns stay in place.
/// </summary>
public static class ExcelReader
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRel = "http://schemas.openxmlformats.org/package/2006/relationships";

    /// <summary>The first sheet's rows, each a list of cell texts. Throws <see cref="InvalidDataException"/> if it is no workbook.</summary>
    public static List<List<string>> Read(string path, CultureInfo? culture = null)
    {
        // Shared, so a workbook open in Excel (which keeps it open while it is being edited) can still be read.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Read(stream, culture);
    }

    /// <summary>The first sheet's rows from a workbook in <paramref name="stream"/>.</summary>
    public static List<List<string>> Read(Stream stream, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        try
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            var shared = SharedStrings(zip);
            var formats = CellFormats(zip);
            var sheet = Load(zip, FirstSheetPath(zip)) ?? throw new InvalidDataException(Strings.DataNotWorkbook);
            var rows = new List<List<string>>();
            foreach (var row in sheet.Descendants(Main + "row"))
            {
                var cells = new List<string>();
                foreach (var cell in row.Elements(Main + "c"))
                {
                    // A cell's place comes from its reference (C5 is the third column), as empty cells are left out.
                    int column = ColumnOf((string?)cell.Attribute("r")) ?? cells.Count;
                    while (cells.Count < column) cells.Add("");
                    cells.Add(CellText(cell, shared, formats, culture));
                }
                // Rows can be left out too (an empty row): keep the numbering so row 3 is the third line.
                int number = (int?)row.Attribute("r") ?? rows.Count + 1;
                while (rows.Count < number - 1) rows.Add([]);
                rows.Add(cells);
            }
            return rows;
        }
        catch (Exception ex) when (ex is InvalidDataException or System.Xml.XmlException or FormatException)
        {
            throw new InvalidDataException(Strings.DataNotWorkbook, ex);
        }
    }

    private static XDocument? Load(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path);
        if (entry is null) return null;
        using var s = entry.Open();
        return XDocument.Load(s);
    }

    /// <summary>The part the workbook's first sheet is kept in (normally xl/worksheets/sheet1.xml).</summary>
    private static string FirstSheetPath(ZipArchive zip)
    {
        var book = Load(zip, "xl/workbook.xml");
        var first = book?.Descendants(Main + "sheet").FirstOrDefault();
        string? id = (string?)first?.Attribute(Rel + "id");
        var rels = Load(zip, "xl/_rels/workbook.xml.rels");
        string? target = rels?.Root?.Elements(PackageRel + "Relationship")
            .FirstOrDefault(r => (string?)r.Attribute("Id") == id)?.Attribute("Target")?.Value;
        if (target is null) return "xl/worksheets/sheet1.xml";
        return target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;
    }

    /// <summary>The book's shared texts, in order (a text cell holds its index into them).</summary>
    private static List<string> SharedStrings(ZipArchive zip) =>
        Load(zip, "xl/sharedStrings.xml")?.Root?.Elements(Main + "si").Select(Text).ToList() ?? [];

    /// <summary>All the text runs of a string item (rich text is several runs), without phonetic hints.</summary>
    private static string Text(XElement item) =>
        string.Concat(item.Descendants(Main + "t").Where(t => t.Parent?.Name != Main + "rPh").Select(t => t.Value));

    /// <summary>For each cell style (by index), its number format: the format code, or null for General.</summary>
    private static List<string?> CellFormats(ZipArchive zip)
    {
        var styles = Load(zip, "xl/styles.xml")?.Root;
        if (styles is null) return [];
        var custom = styles.Element(Main + "numFmts")?.Elements(Main + "numFmt")
            .ToDictionary(f => (int)f.Attribute("numFmtId")!, f => (string?)f.Attribute("formatCode")) ?? [];
        return styles.Element(Main + "cellXfs")?.Elements(Main + "xf")
            .Select(xf => (int?)xf.Attribute("numFmtId") is int id ? BuiltInFormat(id) ?? custom.GetValueOrDefault(id) : null)
            .ToList() ?? [];
    }

    /// <summary>The built-in formats that matter here: decimals, percent and the dates and times.</summary>
    private static string? BuiltInFormat(int id) => id switch
    {
        1 or 3 => "0", 2 or 4 => "0.00", 9 => "0%", 10 => "0.00%",
        14 or 15 or 16 or 17 or 22 => "d", 18 or 19 or 20 or 21 or 45 or 46 or 47 => "t",
        _ => null,
    };

    /// <summary>The zero-based column of a reference such as "C5" (2); null if it has none.</summary>
    internal static int? ColumnOf(string? reference)
    {
        if (string.IsNullOrEmpty(reference)) return null;
        int column = 0, i = 0;
        for (; i < reference.Length && char.IsAsciiLetter(reference[i]); i++)
            column = column * 26 + (char.ToUpperInvariant(reference[i]) - 'A' + 1);
        return i == 0 ? null : column - 1;
    }

    private static string CellText(XElement cell, List<string> shared, List<string?> formats, CultureInfo culture)
    {
        string type = (string?)cell.Attribute("t") ?? "n";
        string? value = cell.Element(Main + "v")?.Value;
        switch (type)
        {
            case "s": return int.TryParse(value, out int i) && i >= 0 && i < shared.Count ? shared[i] : "";
            case "inlineStr": return cell.Element(Main + "is") is { } inline ? Text(inline) : "";
            case "b": return value == "1" ? "TRUE" : value == "0" ? "FALSE" : value ?? "";
            case "str" or "e": return value ?? ""; // a formula's text result, or an error such as #N/A
        }
        if (value is null || !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
            return value ?? "";
        string? format = (int?)cell.Attribute("s") is int s && s < formats.Count ? formats[s] : null;
        return ExcelNumber.Format(number, format, culture);
    }
}
