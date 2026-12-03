using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;

namespace LabelPrinter.Tests;

/// <summary>Every UI text exists in every language, with the same placeholders.</summary>
public partial class LocalizationTests
{
    public static TheoryData<string> LanguageCodes => new(Localization.Languages.Select(l => l.Code));

    [Theory]
    [MemberData(nameof(LanguageCodes))]
    public void Every_text_is_translated_with_the_same_placeholders(string code)
    {
        var rm = Strings.ResourceManager;
        var neutral = rm.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: false)!;
        var culture = new CultureInfo(code);

        foreach (DictionaryEntry entry in neutral)
        {
            string key = (string)entry.Key;
            string english = (string)entry.Value!;
            string? translated = rm.GetString(key, culture);

            Assert.False(string.IsNullOrWhiteSpace(translated), $"{code}: '{key}' is empty");
            Assert.Equal(Placeholders(english), Placeholders(translated!));
        }
    }

    [Fact]
    public void Norwegian_has_its_own_satellite_text_not_the_english_fallback()
    {
        var nb = Strings.ResourceManager.GetResourceSet(new CultureInfo("nb"), createIfNotExists: true, tryParents: false);

        Assert.NotNull(nb);
        Assert.Equal("Skriv ut", nb!.GetString(nameof(Strings.Print)));
    }

    [Theory]
    [InlineData("en", "On – battery 100 %, labels OK")]
    [InlineData("nb", "På – batteri 100 %, etiketter OK")]
    public void Printer_state_reads_in_the_ui_language(string code, string expected)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(code);
            var state = new PrinterState(PrinterPower.On, BatteryPercent: 100, PaperOk: true, CoverOpen: false);
            Assert.Equal(expected, state.ToString());
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    [Theory]
    [InlineData("Blåbærsyltetøy\nÆØÅ æøå", true)]
    [InlineData("Hello!\nLabel Printer", true)]
    [InlineData("Syltetøy 2026", false)]
    [InlineData(null, false)]
    public void Untouched_sample_text_is_recognised_in_any_language(string? text, bool expected)
    {
        Assert.Equal(expected, Localization.IsSampleText(text));
    }

    private static List<string> Placeholders(string s) =>
        PlaceholderRegex().Matches(s).Select(m => m.Value).Order().ToList();

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex PlaceholderRegex();
}
