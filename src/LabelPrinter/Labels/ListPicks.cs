namespace LabelPrinter;

/// <summary>
/// Which labels a list prints: the rows chosen ("1-5, 8, 12-", or all), and how many copies of each, either
/// the copies field or a number from a column of the row (for a list that says how many of each it needs).
/// </summary>
public static class ListPicks
{
    /// <summary>The most copies a column may ask for of one row, so a typo cannot start thousands.</summary>
    public const int MaxCopies = 999;

    /// <summary>
    /// The rows <paramref name="text"/> names, as 0-based indices into a list of <paramref name="count"/> rows,
    /// in the order written and each once. Numbers are 1-based; "a-b" is a range, "a-" runs to the end and
    /// "-b" from the start; commas, semicolons or spaces separate them. Blank text is every row. Null when the
    /// text cannot be read, or names no row of the list.
    /// </summary>
    public static List<int>? ParseRows(string? text, int count)
    {
        if (string.IsNullOrWhiteSpace(text)) return [.. Enumerable.Range(0, count)];
        var picked = new List<int>();
        var seen = new HashSet<int>();
        // "3 - 7" is one range: spaces round a dash are closed up before the text is split.
        string compact = System.Text.RegularExpressions.Regex.Replace(text, @"\s*[-–]\s*", "-");
        foreach (string part in compact.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            int dash = part.IndexOf('-');
            int from, to;
            if (dash < 0)
            {
                if (!int.TryParse(part, out from)) return null;
                to = from;
            }
            else
            {
                string a = part[..dash], b = part[(dash + 1)..];
                from = a.Length == 0 ? 1 : int.TryParse(a, out int x) ? x : -1;
                to = b.Length == 0 ? count : int.TryParse(b, out int y) ? y : -1;
                if (from < 0 || to < 0) return null;
            }
            if (from < 1 || to < from) return null;
            for (int row = from; row <= Math.Min(to, count); row++)
                if (seen.Add(row - 1)) picked.Add(row - 1);
        }
        return picked.Count > 0 ? picked : null;
    }

    /// <summary>
    /// How many copies of <paramref name="row"/> print: the whole number in its <paramref name="column"/>
    /// (0 leaves the row out; at most <see cref="MaxCopies"/>), or <paramref name="copies"/> without a column,
    /// or when the cell is blank or not a number.
    /// </summary>
    public static int CopiesOf(IReadOnlyDictionary<string, string> row, string? column, int copies)
    {
        if (column is null || !row.TryGetValue(column, out string? cell)) return copies;
        return int.TryParse(cell.Trim(), out int n) && n >= 0 ? Math.Min(n, MaxCopies) : copies;
    }

    /// <summary>
    /// The list row of every label in print order: each picked row, repeated for its copies.
    /// </summary>
    public static List<int> Plan(IReadOnlyList<IReadOnlyDictionary<string, string>> rows, IReadOnlyList<int> picked,
        string? copiesColumn, int copies)
    {
        var plan = new List<int>();
        foreach (int r in picked)
            plan.AddRange(Enumerable.Repeat(r, CopiesOf(rows[r], copiesColumn, copies)));
        return plan;
    }

    /// <summary>
    /// The text for <paramref name="picked"/> rows (0-based) of a list of <paramref name="count"/>, as
    /// <see cref="ParseRows"/> reads it: "" for every row in order, otherwise numbers and ranges ("1-5, 8, 12-").
    /// </summary>
    public static string FormatRows(IEnumerable<int> picked, int count)
    {
        var rows = picked.Where(r => r >= 0 && r < count).Distinct().Order().ToList();
        if (rows.Count == count) return "";
        var parts = new List<string>();
        for (int i = 0; i < rows.Count;)
        {
            int start = rows[i], end = start;
            while (i + 1 < rows.Count && rows[i + 1] == end + 1) end = rows[++i];
            i++;
            parts.Add(start == end ? $"{start + 1}" : end == count - 1 && end - start > 1 ? $"{start + 1}-" : $"{start + 1}-{end + 1}");
        }
        return string.Join(", ", parts);
    }

    /// <summary>The column that most likely holds how many of each row: "antall", "copies", "qty" and the like.</summary>
    public static string? GuessCopiesColumn(IEnumerable<string> columns) =>
        columns.FirstOrDefault(c => c.Trim().ToLowerInvariant() is "antall" or "ant" or "ant." or "eksemplarer" or "kopier"
            or "copies" or "count" or "qty" or "quantity" or "amount");
}
