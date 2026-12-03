using System.Globalization;

namespace LabelPrinter;

/// <summary>Chooses the language of the user interface.</summary>
public static class Localization
{
    /// <summary>Languages the app has text for, with their names in their own language.</summary>
    public static readonly IReadOnlyList<(string Code, string NativeName)> Languages =
    [
        ("nb", "Norsk (bokmål)"),
        ("en", "English"),
    ];

    /// <summary>The user's Windows display language, captured before the app changes anything.</summary>
    private static readonly CultureInfo SystemUiCulture = CultureInfo.CurrentUICulture;

    /// <summary>The culture for a language code from the settings; null or empty = follow Windows.</summary>
    public static CultureInfo Resolve(string? code)
    {
        if (!string.IsNullOrEmpty(code) && Languages.Any(l => l.Code == code))
            return new CultureInfo(code);

        // Norwegian in any form (bokmål, nynorsk, "no") gets the Norwegian text; everything else English.
        return SystemUiCulture.TwoLetterISOLanguageName is "nb" or "nn" or "no"
            ? new CultureInfo("nb")
            : new CultureInfo("en");
    }

    /// <summary>True if the text is the sample text of any language (so it was never edited).</summary>
    public static bool IsSampleText(string? text) =>
        text is not null && Languages.Any(l =>
            NormalizeLineBreaks(Strings.ResourceManager.GetString(nameof(Strings.SampleText), new CultureInfo(l.Code)))
            == NormalizeLineBreaks(text));

    /// <summary>The resource files store line breaks as CRLF, the text box as CRLF, settings as LF: compare as LF.</summary>
    private static string? NormalizeLineBreaks(string? s) => s?.Replace("\r\n", "\n");

    /// <summary>Switches the UI language. Number formats keep following the Windows region settings.</summary>
    public static void Apply(string? code)
    {
        var culture = Resolve(code);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }
}
