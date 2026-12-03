using System.Globalization;
using System.Text;

namespace LabelPrinter;

/// <summary>
/// Fills in variables in label text (and in a code's data) when a label is drawn.
/// <list type="table">
/// <listheader><term>Variable</term><description>Becomes</description></listheader>
/// <item><term><c>{dato}</c> / <c>{date}</c></term><description>today's date, e.g. 03.12.2026</description></item>
/// <item><term><c>{dato+14}</c>, <c>{dato-1}</c></term><description>a date this many days from today</description></item>
/// <item><term><c>{dato:MMMM yyyy}</c></term><description>a date in any .NET date format, e.g. "desember 2026"</description></item>
/// <item><term><c>{tid}</c> / <c>{time}</c></term><description>the time, e.g. 14:05 (also takes a format)</description></item>
/// <item><term><c>{nr}</c> / <c>{counter}</c></term><description>a number that goes up by one per copy</description></item>
/// <item><term><c>{nr:000}</c></term><description>the number in any .NET number format, e.g. 007</description></item>
/// <item><term><c>{{</c> and <c>}}</c></term><description>a literal { or }</description></item>
/// </list>
/// Norwegian and English names both work whatever the app's language, and case does not matter.
/// Anything not understood (an unknown name, a broken format) is left as typed, so the user sees it
/// in the preview instead of it silently disappearing.
/// </summary>
public static class LabelVariables
{
    private enum Kind { Date, Time, Counter }

    /// <summary>The variable names, Norwegian first: the first is what the insert menu uses.</summary>
    private static readonly Dictionary<string, Kind> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["dato"] = Kind.Date, ["date"] = Kind.Date,
        ["tid"] = Kind.Time, ["time"] = Kind.Time,
        ["nr"] = Kind.Counter, ["counter"] = Kind.Counter,
    };

    /// <summary>
    /// The variable names in the given language ("nb" or "en"), for inserting into text.
    /// </summary>
    public static (string Date, string Time, string Counter) NamesFor(string language) =>
        language == "nb" ? ("dato", "tid", "nr") : ("date", "time", "counter");

    /// <summary>Replaces the variables in <paramref name="text"/>.</summary>
    /// <param name="now">The date and time to use (the same for every copy of one print).</param>
    /// <param name="counter">The number for <c>{nr}</c>: the first copy's number, plus one per copy after it.</param>
    /// <param name="culture">How dates and numbers are written; the user's regional settings by default.</param>
    public static string Expand(string? text, DateTime now, int counter, CultureInfo? culture = null)
    {
        if (string.IsNullOrEmpty(text) || (text.IndexOf('{') < 0 && text.IndexOf('}') < 0))
            return text ?? "";
        culture ??= CultureInfo.CurrentCulture;

        var result = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            // Doubled braces stand for one literal brace.
            if ((c == '{' || c == '}') && i + 1 < text.Length && text[i + 1] == c)
            {
                result.Append(c);
                i++;
                continue;
            }
            int end = c == '{' ? text.IndexOf('}', i + 1) : -1;
            if (end < 0 || text.IndexOf('{', i + 1, end - i - 1) >= 0)
            {
                result.Append(c); // a lone brace, or one with another '{' before it closes
                continue;
            }

            string token = text.Substring(i + 1, end - i - 1);
            result.Append(TryExpand(token, now, counter, culture) ?? text.Substring(i, end - i + 1));
            i = end;
        }
        return result.ToString();
    }

    /// <summary>True if the text has a counter, so every copy differs and must be drawn separately.</summary>
    public static bool UsesCounter(string? text) =>
        !string.IsNullOrEmpty(text) && Expand(text, DateTime.MinValue, 1, CultureInfo.InvariantCulture)
            != Expand(text, DateTime.MinValue, 2, CultureInfo.InvariantCulture);

    /// <summary>
    /// The value of one variable, from what is between the braces: a name, then optionally a day offset
    /// (dates only) and a colon with a format. Null if it is not a variable this understands.
    /// </summary>
    private static string? TryExpand(string token, DateTime now, int counter, CultureInfo culture)
    {
        int colon = token.IndexOf(':');
        string head = colon < 0 ? token : token[..colon];
        string? format = colon < 0 ? null : token[(colon + 1)..];
        if (format is { Length: 0 }) return null;

        // The name is the leading letters; what follows may be a day offset such as +14 or -1.
        int nameEnd = 0;
        while (nameEnd < head.Length && char.IsLetter(head[nameEnd])) nameEnd++;
        if (!Names.TryGetValue(head[..nameEnd].Trim(), out var kind)) return null;

        string offsetText = head[nameEnd..].Trim();
        int days = 0;
        if (offsetText.Length > 0)
        {
            if (kind != Kind.Date || offsetText[0] is not ('+' or '-')
                || !int.TryParse(offsetText, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out days)
                || Math.Abs(days) > 36500)
                return null;
        }

        try
        {
            return kind switch
            {
                Kind.Date => now.AddDays(days).ToString(format ?? "d", culture),
                Kind.Time => now.ToString(format ?? "t", culture),
                _ => counter.ToString(format ?? "0", culture),
            };
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
