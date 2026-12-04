using System.Globalization;

namespace LabelPrinter;

/// <summary>
/// The order a list column sorts in, as a person expects: numbers by size ("9,90" before "49,90"), dates by
/// time ("01.02.2027" after "24.12.2026"), text in the language's alphabet (æ, ø, å last in Norwegian), case
/// ignored. Blank cells go last either way, so sorting down does not bring empty rows to the top.
/// </summary>
public static class ListSort
{
    /// <summary>
    /// Compares two cells: as numbers when both are numbers, as dates when both are dates, otherwise as text.
    /// Blank cells sort after everything else (also when sorting down, see <paramref name="descending"/>).
    /// </summary>
    public static int Compare(string? a, string? b, CultureInfo culture, bool descending = false)
    {
        a = a?.Trim() ?? "";
        b = b?.Trim() ?? "";
        if (a.Length == 0 || b.Length == 0) return a.Length == 0 ? (b.Length == 0 ? 0 : 1) : -1; // blanks last
        int order;
        if (Number(a, culture) is decimal x && Number(b, culture) is decimal y) order = x.CompareTo(y);
        else if (Date(a, culture) is DateTime d && Date(b, culture) is DateTime e) order = d.CompareTo(e);
        else order = string.Compare(a, b, culture, CompareOptions.IgnoreCase);
        return descending ? -order : order;
    }

    private static decimal? Number(string s, CultureInfo culture)
    {
        // "49,90", "1 234", "kr 49,90", "15 %": the number in it, if that is all there is.
        string bare = s.Replace("kr", "", StringComparison.OrdinalIgnoreCase).Replace("%", "").Replace(' ', ' ').Trim();
        return decimal.TryParse(bare, NumberStyles.Number, culture, out decimal n) ? n : null;
    }

    private static DateTime? Date(string s, CultureInfo culture) =>
        DateTime.TryParse(s, culture, DateTimeStyles.AllowWhiteSpaces, out var d) && s.Any(char.IsDigit) && s.Any(c => !char.IsDigit(c)) ? d : null;
}
