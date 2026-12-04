using System.Globalization;
using System.Text;

namespace LabelPrinter;

/// <summary>
/// Fills in variables in label text (and in a code's data) when a label is drawn.
/// <list type="table">
/// <listheader><term>Variable</term><description>Becomes</description></listheader>
/// <item><term><c>{date}</c></term><description>today's date, e.g. 03.12.2026</description></item>
/// <item><term><c>{date+14}</c>, <c>{date-1}</c></term><description>a date this many days from today</description></item>
/// <item><term><c>{date+2w}</c>, <c>{date+1m}</c>, <c>{date+1y}</c></term><description>weeks, months or years from today
/// (a month on from 31 January is the last day of February)</description></item>
/// <item><term><c>{week}</c>, <c>{week+1}</c></term><description>the week number (ISO, as in Norway), also with an offset
/// and a number format (<c>{week:00}</c>)</description></item>
/// <item><term><c>{date:MMMM yyyy}</c></term><description>a date in any .NET date format, e.g. "desember 2026"</description></item>
/// <item><term><c>{time}</c></term><description>the time, e.g. 14:05 (also takes a format)</description></item>
/// <item><term><c>{counter}</c></term><description>a number that goes up by one per copy</description></item>
/// <item><term><c>{counter:000}</c></term><description>the number in any .NET number format, e.g. 007</description></item>
/// <item><term><c>{{</c> and <c>}}</c></term><description>a literal { or }</description></item>
/// <item><term><c>{name}</c>, <c>{Best før}</c></term><description>a column of the list being printed
/// (see <see cref="LabelData"/>): that row's value, as it is in the file</description></item>
/// </list>
/// The names are English in every language, so a label file means the same to everyone; case does not matter.
/// Dates and numbers are still written the user's way (Norwegian month names, decimal comma).
/// Anything not understood (an unknown name, a broken format) is left as typed, so the user sees it
/// in the preview instead of it silently disappearing.
/// </summary>
public static class LabelVariables
{
    private enum Kind { Date, Time, Counter, Week }

    /// <summary>The variable names.</summary>
    public const string Date = "date", Time = "time", Counter = "counter", Week = "week";

    private static readonly Dictionary<string, Kind> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        [Date] = Kind.Date,
        [Time] = Kind.Time,
        [Counter] = Kind.Counter,
        [Week] = Kind.Week,
    };

    /// <summary>Replaces the variables in <paramref name="text"/>.</summary>
    /// <param name="now">The date and time to use (the same for every copy of one print).</param>
    /// <param name="counter">The number for <c>{counter}</c>: the first copy's number, plus one per copy after it.</param>
    /// <param name="culture">How dates and numbers are written; the user's regional settings by default.</param>
    /// <param name="fields">The current row of a list, by column name (case ignored). A column wins over a
    /// built-in variable of the same name, so a list with a "date" column prints its own dates.
    /// Values go in as they are: a value that looks like a variable is not filled in again.</param>
    public static string Expand(string? text, DateTime now, int counter, CultureInfo? culture = null,
        IReadOnlyDictionary<string, string>? fields = null) => Expand(text, now, counter, culture, fields, unknown: null);

    /// <summary>
    /// The names in braces in <paramref name="text"/> that are neither a variable nor one of
    /// <paramref name="fields"/>: list columns the text needs but the row does not have (left as "{Name}").
    /// </summary>
    public static IReadOnlyList<string> UnknownNames(string? text, IReadOnlyDictionary<string, string>? fields)
    {
        var names = new List<string>();
        Expand(text, DateTime.Now, 1, CultureInfo.InvariantCulture, fields, names.Add);
        return names;
    }

    private static string Expand(string? text, DateTime now, int counter, CultureInfo? culture,
        IReadOnlyDictionary<string, string>? fields, Action<string>? unknown)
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
            string? value = fields is not null && fields.TryGetValue(token.Trim(), out var field)
                ? field
                : TryExpand(token, now, counter, culture);
            if (value is null) unknown?.Invoke(token.Trim());
            result.Append(value ?? text.Substring(i, end - i + 1));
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
        var day = now;
        if (offsetText.Length > 0)
        {
            // A bare number is days for a date and weeks for a week number ({week+1} is next week).
            if (kind is not (Kind.Date or Kind.Week) || Moved(now, offsetText, kind == Kind.Week ? 'w' : 'd') is not DateTime moved)
                return null;
            day = moved;
        }

        try
        {
            return kind switch
            {
                Kind.Date => day.ToString(format ?? "d", culture),
                Kind.Time => now.ToString(format ?? "t", culture),
                Kind.Week => ISOWeek.GetWeekOfYear(day).ToString(format ?? "0", culture),
                _ => counter.ToString(format ?? "0", culture),
            };
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// The day an offset such as +14, -1, +2w, +1m or +1y leads to (<paramref name="plain"/> if no unit is
    /// given; d, w, m, y in either case; spaces ignored); null if it is not one, or reaches past a hundred years.
    /// </summary>
    private static DateTime? Moved(DateTime now, string offset, char plain)
    {
        offset = offset.Replace(" ", "");
        char unit = char.ToLowerInvariant(offset[^1]);
        string number = unit is 'd' or 'w' or 'm' or 'y' ? offset[..^1] : offset;
        if (!char.IsAsciiLetter(offset[^1])) unit = plain;
        if (number.Length < 2 || number[0] is not ('+' or '-')
            || !int.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n))
            return null;
        int days = unit switch { 'w' => n * 7, 'm' => n * 31, 'y' => n * 366, _ => n };
        if (Math.Abs(days) > 36600) return null;
        return unit switch
        {
            'w' => now.AddDays(n * 7),
            'm' => now.AddMonths(n),
            'y' => now.AddYears(n),
            _ => now.AddDays(n),
        };
    }
}
