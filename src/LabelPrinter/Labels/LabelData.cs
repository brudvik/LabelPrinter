using System.Text;

namespace LabelPrinter;

/// <summary>
/// A list to print labels from: one label per row, the columns usable as variables ({name}, {price}).
/// Read from a CSV file or an Excel workbook (.xlsx, its first sheet) whose first line names the columns.
/// <para>
/// Made to read what people actually have: files saved by Excel (which in Norway uses ';' between
/// fields and the old Windows-1252 encoding), by Google Sheets or LibreOffice (',' and UTF-8),
/// tab-separated text, or a plain list with one value per line.
/// </para>
/// </summary>
public sealed class LabelData
{
    private LabelData(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyDictionary<string, string>> rows)
    {
        Columns = columns;
        Rows = rows;
    }

    /// <summary>Column names, in file order, from the first line.</summary>
    public IReadOnlyList<string> Columns { get; }

    /// <summary>
    /// The rows after the header, blank lines left out. Each maps a column name (case ignored) to its value;
    /// a row shorter than the header has "" for the missing columns.
    /// </summary>
    public IReadOnlyList<IReadOnlyDictionary<string, string>> Rows { get; }

    /// <summary>
    /// The list with <paramref name="edits"/> laid over it: those cells hold the changed values. Changes to rows
    /// or columns the list no longer has are left out. The same list when there are none.
    /// </summary>
    public LabelData WithEdits(DataEdits? edits)
    {
        if (edits is not { Count: > 0 }) return this;
        var rows = Rows.Select(r => new Dictionary<string, string>(r, StringComparer.OrdinalIgnoreCase)).ToList();
        foreach (var e in edits)
            if (e.Row >= 0 && e.Row < rows.Count && rows[e.Row].ContainsKey(e.Column))
                rows[e.Row][e.Column] = e.Value;
        return new LabelData(Columns, rows);
    }

    /// <summary>
    /// Reads a CSV file or an Excel workbook (by its extension). Throws <see cref="InvalidDataException"/> if it
    /// holds no columns, or is an old Excel file (.xls), which would need Excel's binary format.
    /// </summary>
    public static LabelData Load(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".xlsx" or ".xlsm" => FromRecords(ExcelReader.Read(path)),
        ".xls" => throw new InvalidDataException(Strings.DataOldExcel),
        _ => Parse(Decode(File.ReadAllBytes(path))),
    };

    /// <summary>
    /// Reads CSV text: the separator (';', ',' or tab) is the one used most in the first line, outside quotes;
    /// with none of them, each line is one value. Quoted fields may hold separators, line breaks and
    /// doubled quotes ("") as in RFC 4180.
    /// </summary>
    public static LabelData Parse(string text) => FromRecords(SplitRecords(text, DetectSeparator(text)));

    /// <summary>The list from rows of fields, the first naming the columns; rows with nothing in them are left out.</summary>
    public static LabelData FromRecords(IEnumerable<List<string>> records)
    {
        var lines = records.Where(r => r.Any(f => f.Trim().Length > 0)).ToList();
        if (lines.Count == 0)
            throw new InvalidDataException(Strings.DataEmpty);

        // Column names: trimmed; a blank one gets a name, and a repeated one a number, so all can be used.
        var columns = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < lines[0].Count; i++)
        {
            string name = lines[0][i].Trim();
            if (name.Length == 0) name = $"column{i + 1}";
            string unique = name;
            for (int n = 2; !seen.Add(unique); n++) unique = $"{name}{n}";
            columns.Add(unique);
        }

        var rows = new List<IReadOnlyDictionary<string, string>>();
        foreach (var record in lines.Skip(1))
        {
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < columns.Count; i++)
                row[columns[i]] = i < record.Count ? record[i] : "";
            rows.Add(row);
        }
        return new LabelData(columns, rows);
    }

    /// <summary>
    /// The file's text. UTF-8 when the bytes are valid UTF-8 (a byte order mark is dropped);
    /// otherwise Windows-1252, which is what Excel writes for "CSV (semicolon separated)" on a Norwegian PC.
    /// </summary>
    internal static string Decode(byte[] bytes)
    {
        try
        {
            var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            string text = utf8.GetString(bytes);
            return text.Length > 0 && text[0] == (char)0xFEFF ? text[1..] : text;
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(1252).GetString(bytes);
        }
    }

    /// <summary>The separator used most often in the first line, not counting any inside quotes; '\0' if none.</summary>
    internal static char DetectSeparator(string text)
    {
        var counts = new Dictionary<char, int> { [';'] = 0, [','] = 0, ['\t'] = 0 };
        bool quoted = false;
        foreach (char c in text)
        {
            if (c == '"') quoted = !quoted;
            else if (!quoted && (c == '\n' || c == '\r')) break;
            else if (!quoted && counts.ContainsKey(c)) counts[c]++;
        }
        var best = counts.MaxBy(kv => kv.Value);
        return best.Value > 0 ? best.Key : '\0';
    }

    /// <summary>Splits the text into records of fields, following CSV quoting rules.</summary>
    private static List<List<string>> SplitRecords(string text, char separator)
    {
        var records = new List<List<string>>();
        var record = new List<string>();
        var field = new StringBuilder();
        bool quoted = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                if (c != '"') field.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; } // "" inside quotes
                else quoted = false;
            }
            else if (c == '"' && field.Length == 0)
            {
                quoted = true; // quotes count only at the start of a field
            }
            else if (c == separator)
            {
                record.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                record.Add(field.ToString());
                field.Clear();
                records.Add(record);
                record = [];
            }
            else
            {
                field.Append(c);
            }
        }
        if (field.Length > 0 || record.Count > 0)
        {
            record.Add(field.ToString());
            records.Add(record);
        }
        return records;
    }
}
