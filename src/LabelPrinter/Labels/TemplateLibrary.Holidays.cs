using System.Globalization;

namespace LabelPrinter;

/// <summary>
/// The holiday templates: gift tags, an advent calendar, Christmas baking, Easter, the national day,
/// Halloween, birthdays, place cards, weddings, confirmations and christenings. Most carry a motif (see
/// <see cref="Motifs"/>), printed as a crisp picture beside the text. Some belong to one language: 17 May is
/// Norway's national day, Thanksgiving an American (and English-speaking) holiday.
/// </summary>
public sealed partial class TemplateLibrary
{
    /// <summary>The holiday templates for the app's language.</summary>
    private static IEnumerable<LabelTemplate> HolidayTemplates()
    {
        bool norwegian = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName is "nb" or "nn" or "no";

        yield return Festive("giftblank", Strings.TplGiftBlank, Strings.TplGiftBlankDesc, Strings.TplGiftBlankText, "gift",
            Holiday.Christmas, bold: false, hAlign: 0);
        yield return Festive("giftlist", Strings.TplGiftList, Strings.TplGiftListDesc, Strings.TplGiftListText, "gift",
            Holiday.Christmas);
        yield return Festive("christmas", Strings.TplChristmas, Strings.TplChristmasDesc, Strings.TplChristmasText, "tree",
            Holiday.Christmas);
        // One label per day: print 24 copies, numbered from 1 by {counter}.
        yield return Festive("advent", Strings.TplAdvent, Strings.TplAdventDesc, "{counter}", "star",
            Holiday.Christmas);
        yield return Festive("baking", Strings.TplBaking, Strings.TplBakingDesc, Strings.TplBakingText, "cookie",
            Holiday.Christmas);
        yield return Festive("newyear", Strings.TplNewYear, Strings.TplNewYearDesc, Strings.TplNewYearText, "fireworks",
            Holiday.NewYear);
        yield return Festive("valentine", Strings.TplValentine, Strings.TplValentineDesc, Strings.TplValentineText, "heart",
            Holiday.Valentine);
        yield return Festive("easteregg", Strings.TplEasterEgg, Strings.TplEasterEggDesc, Strings.TplEasterEggText, "rabbit",
            Holiday.Easter);
        yield return Festive("easter", Strings.TplEaster, Strings.TplEasterDesc, Strings.TplEasterText, "chick",
            Holiday.Easter);
        if (norwegian)
            yield return Festive("nationalday", "17. mai", Strings.TplNationalDayDesc, "Hipp hurra!\n17. mai", "flag",
                Holiday.NationalDay);
        yield return Festive("halloween", Strings.TplHalloween, Strings.TplHalloweenDesc, Strings.TplHalloweenText, "pumpkin",
            Holiday.Halloween);
        if (!norwegian)
            yield return Festive("thanksgiving", "Thanksgiving", Strings.TplThanksgivingDesc, "Happy\nThanksgiving!", "turkey",
                Holiday.Thanksgiving);

        // All year round: no date to sort by.
        yield return Festive("birthday", Strings.TplBirthday, Strings.TplBirthdayDesc, Strings.TplBirthdayText, "cake", null);
        yield return Festive("placecard", Strings.TplPlaceCard, Strings.TplPlaceCardDesc, Strings.TplPlaceCardText, null, null);
        yield return Festive("wedding", Strings.TplWedding, Strings.TplWeddingDesc, Strings.TplWeddingText, "ring", null);
        yield return Festive("confirmation", Strings.TplConfirmation, Strings.TplConfirmationDesc, Strings.TplConfirmationText, "dove", null);
        yield return Festive("christening", Strings.TplChristening, Strings.TplChristeningDesc, Strings.TplChristeningText, "teddy", null);
    }

    /// <summary>A holiday template: the text, and the motif (if any) as a crisp black-and-white picture.</summary>
    private static LabelTemplate Festive(string id, string name, string description, string text, string? motif,
        Holiday? holiday, bool bold = true, int hAlign = 1) =>
        new("builtin:" + id, name, TemplateCategory.Holidays, description, Label(text, bold, hAlign,
            picture: Motifs.PictureData(motif ?? "") is string data ? new PictureElement { Picture = data, Dither = false } : null))
        { Holiday = holiday };
}
