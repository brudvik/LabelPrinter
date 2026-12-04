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

        yield return Festive("giftblank", Strings.TplGiftBlank, Strings.TplGiftBlankDesc, GiftTag("gift"), Holiday.Christmas);
        yield return Festive("giftlist", Strings.TplGiftList, Strings.TplGiftListDesc, Beside(Strings.TplGiftListText, "gift"),
            Holiday.Christmas);
        yield return Festive("christmas", Strings.TplChristmas, Strings.TplChristmasDesc, Above(Strings.TplChristmasText, "tree"),
            Holiday.Christmas);
        // One label per day: print 24 copies, numbered from 1 by {counter}.
        yield return Festive("advent", Strings.TplAdvent, Strings.TplAdventDesc, Above("{counter}", "star"),
            Holiday.Christmas);
        yield return Festive("baking", Strings.TplBaking, Strings.TplBakingDesc, Beside(Strings.TplBakingText, "cookie"),
            Holiday.Christmas);
        yield return Festive("newyear", Strings.TplNewYear, Strings.TplNewYearDesc, Above(Strings.TplNewYearText, "fireworks"),
            Holiday.NewYear);
        yield return Festive("valentine", Strings.TplValentine, Strings.TplValentineDesc, Beside(Strings.TplValentineText, "heart"),
            Holiday.Valentine);
        yield return Festive("easteregg", Strings.TplEasterEgg, Strings.TplEasterEggDesc, Beside(Strings.TplEasterEggText, "rabbit"),
            Holiday.Easter);
        yield return Festive("easter", Strings.TplEaster, Strings.TplEasterDesc, Above(Strings.TplEasterText, "chick"),
            Holiday.Easter);
        if (norwegian)
            yield return Festive("nationalday", "17. mai", Strings.TplNationalDayDesc, Above("Hipp hurra!\n17. mai", "flag"),
                Holiday.NationalDay);
        yield return Festive("halloween", Strings.TplHalloween, Strings.TplHalloweenDesc, Beside(Strings.TplHalloweenText, "pumpkin"),
            Holiday.Halloween);
        if (!norwegian)
            yield return Festive("thanksgiving", "Thanksgiving", Strings.TplThanksgivingDesc, Above("Happy\nThanksgiving!", "turkey"),
                Holiday.Thanksgiving);

        // All year round: no date to sort by.
        yield return Festive("birthday", Strings.TplBirthday, Strings.TplBirthdayDesc, Above(Strings.TplBirthdayText, "cake"), null);
        yield return Festive("placecard", Strings.TplPlaceCard, Strings.TplPlaceCardDesc, PlaceCard(Strings.TplPlaceCardText), null);
        yield return Festive("wedding", Strings.TplWedding, Strings.TplWeddingDesc, Above(Strings.TplWeddingText, "ring"), null);
        yield return Festive("confirmation", Strings.TplConfirmation, Strings.TplConfirmationDesc, Beside(Strings.TplConfirmationText, "dove"), null);
        yield return Festive("christening", Strings.TplChristening, Strings.TplChristeningDesc, Beside(Strings.TplChristeningText, "teddy"), null);
    }

    /// <summary>A holiday template: its label laid out by one of the designs (see TemplateLibrary.Designs.cs).</summary>
    private static LabelTemplate Festive(string id, string name, string description, LabelDocument design, Holiday? holiday) =>
        new("builtin:" + id, name, TemplateCategory.Holidays, description, design) { Holiday = holiday };
}
