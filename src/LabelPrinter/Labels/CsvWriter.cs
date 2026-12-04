using System.Text;

namespace LabelPrinter;

/// <summary>
/// Writes a list as a CSV file that Excel on a Norwegian PC opens straight into columns: ';' between fields,
/// UTF-8 with a byte order mark (without it Excel reads æøå as Windows-1252), and quotes round a field that
/// holds a ';', a quote or a line break (a quote inside doubled), as <see cref="LabelData"/> reads them.
/// </summary>
public static class CsvWriter
{
    /// <summary>The separator written: what Excel uses for CSV where the decimal mark is a comma.</summary>
    public const char Separator = ';';

    /// <summary>The CSV text: a line naming the columns, then one line per row.</summary>
    public static string ToText(IReadOnlyList<string> columns, IEnumerable<IReadOnlyList<string>> rows)
    {
        var text = new StringBuilder();
        void Line(IEnumerable<string> fields) => text.Append(string.Join(Separator, fields.Select(Quote))).Append("\r\n");
        Line(columns);
        foreach (var row in rows)
            Line(Enumerable.Range(0, columns.Count).Select(i => i < row.Count ? row[i] : ""));
        return text.ToString();
    }

    /// <summary>
    /// Saves the list to <paramref name="path"/>, written to a file beside it first and then moved in, so a
    /// failure half-way never leaves a broken list.
    /// </summary>
    public static void Save(string path, IReadOnlyList<string> columns, IEnumerable<IReadOnlyList<string>> rows)
    {
        string temp = path + ".tmp";
        File.WriteAllText(temp, ToText(columns, rows), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        File.Move(temp, path, overwrite: true);
    }

    private static string Quote(string field) =>
        field.IndexOfAny([Separator, '"', '\r', '\n']) >= 0 || field != field.Trim()
            ? "\"" + field.Replace("\"", "\"\"") + "\""
            : field;
}
