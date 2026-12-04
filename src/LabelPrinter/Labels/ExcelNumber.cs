using System.Globalization;
using System.Text;

namespace LabelPrinter;

/// <summary>
/// Shows a number from an Excel cell roughly as Excel shows it, for a label: Excel keeps dates as days
/// since 1900 and only its number format says a cell is a date, so the format decides. Dates and times are
/// written the user's way (not in Excel's exact pattern, which may be American); numbers get the decimals
/// the format asks for, with the user's decimal sign; a percent format multiplies by 100.
/// </summary>
public static class ExcelNumber
{
    /// <summary>The number as text: <paramref name="format"/> is the cell's format code (null or "General": as it is).</summary>
    public static string Format(double number, string? format, CultureInfo culture)
    {
        string code = Plain(format);
        if (code is "d" || IsDate(code))
        {
            var date = FromSerial(number);
            bool withTime = code is not "d" && HasTime(code) && date.TimeOfDay != TimeSpan.Zero;
            return withTime ? date.ToString("g", culture) : date.ToString("d", culture);
        }
        if (code is "t" || IsTimeOnly(code)) return FromSerial(number).ToString("t", culture);
        bool percent = code.Contains('%');
        if (percent) number *= 100;
        int? decimals = Decimals(code);
        string text = decimals is int d
            ? number.ToString("F" + d, culture)
            : number.ToString("0.###############", culture); // General: no trailing zeros, no exponent
        return percent ? text + " %" : text;
    }

    /// <summary>Excel's day number as a date (day 1 is 1 January 1900; Excel's false 29 February 1900 is allowed for).</summary>
    public static DateTime FromSerial(double serial) =>
        DateTime.FromOADate(serial < 61 && serial >= 1 ? serial + 1 : serial);

    /// <summary>The format without what is not about the kind of value: text in quotes, [colour] and escaped letters.</summary>
    private static string Plain(string? format)
    {
        if (string.IsNullOrEmpty(format) || format.Equals("General", StringComparison.OrdinalIgnoreCase)) return "";
        if (format is "d" or "t") return format;
        var plain = new StringBuilder();
        bool quoted = false, bracket = false;
        for (int i = 0; i < format.Length; i++)
        {
            char c = format[i];
            if (c == '"') quoted = !quoted;
            else if (quoted) continue;
            else if (c == '[') bracket = true;
            else if (c == ']') bracket = false;
            else if (bracket) continue;
            else if (c == '\\' || c == '_' || c == '*') i++; // the next character is shown as it is
            else if (c == ';') break; // the first section is for positive numbers: enough here
            else plain.Append(char.ToLowerInvariant(c));
        }
        return plain.ToString();
    }

    private static bool IsDate(string code) => code.Contains('y') || code.Contains('d') || (code.Contains('m') && !HasTime(code));
    private static bool HasTime(string code) => code.Contains('h') || code.Contains('s');
    private static bool IsTimeOnly(string code) => HasTime(code) && !code.Contains('y') && !code.Contains('d');

    /// <summary>How many decimals a number format shows (the 0s and #s after its point); null for General.</summary>
    private static int? Decimals(string code)
    {
        if (code.Length == 0) return null;
        int point = code.IndexOf('.');
        if (point < 0) return 0;
        int n = 0;
        for (int i = point + 1; i < code.Length && code[i] is '0' or '#' or '?'; i++) n++;
        return n;
    }
}
