using System.Globalization;

namespace LabelPrinter.Tests;

/// <summary>
/// Holiday dates (Easter moves every year), when a holiday is in season, the coming holiday's templates
/// first in the picker, and holiday templates that belong to one language.
/// </summary>
public sealed class HolidaysTests : IDisposable
{
    private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;

    public void Dispose() => CultureInfo.CurrentUICulture = _uiCulture;

    [Theory]
    [InlineData(2025, 4, 20)]
    [InlineData(2026, 4, 5)]
    [InlineData(2027, 3, 28)]
    [InlineData(2038, 4, 25)]   // as late as Easter gets
    [InlineData(2285, 3, 22)]   // as early as Easter gets
    public void Easter_sunday_is_computed(int year, int month, int day)
    {
        Assert.Equal(new DateTime(year, month, day), Holidays.EasterSunday(year));
    }

    [Theory]
    [InlineData(2026, 26)]
    [InlineData(2027, 25)]
    public void Thanksgiving_is_the_fourth_thursday_of_november(int year, int day)
    {
        Assert.Equal(new DateTime(year, 11, day), Holidays.On(Holiday.Thanksgiving, year));
    }

    [Fact]
    public void The_next_holiday_is_this_year_or_next()
    {
        Assert.Equal(new DateTime(2026, 12, 24), Holidays.Next(Holiday.Christmas, new DateTime(2026, 12, 4)));
        Assert.Equal(new DateTime(2026, 12, 24), Holidays.Next(Holiday.Christmas, new DateTime(2026, 12, 24, 18, 0, 0))); // the day itself
        Assert.Equal(new DateTime(2027, 12, 24), Holidays.Next(Holiday.Christmas, new DateTime(2026, 12, 25)));
        Assert.Equal(20, Holidays.DaysUntil(Holiday.Christmas, new DateTime(2026, 12, 4)));
    }

    [Theory]
    [InlineData("2026-11-10", Holiday.Christmas, true)]    // gifts are wrapped weeks ahead
    [InlineData("2026-10-01", Holiday.Christmas, false)]
    [InlineData("2027-03-10", Holiday.Easter, true)]       // Easter 2027 is 28 March
    [InlineData("2027-05-01", Holiday.NationalDay, true)]
    [InlineData("2027-07-01", Holiday.Halloween, false)]
    public void A_holiday_is_in_season_a_while_before(string date, Holiday holiday, bool expected)
    {
        Assert.Equal(expected, Holidays.InSeason(holiday, DateTime.Parse(date, CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void In_december_christmas_comes_first_after_the_blank_label()
    {
        var sorted = TemplateLibrary.SortForSeason(TemplateLibrary.BuiltIn(), new DateTime(2026, 12, 4));
        Assert.True(sorted[0].IsBlank);
        Assert.Equal(Holiday.Christmas, sorted[1].Holiday);
        // Home, kitchen … keep their usual order after the holidays in season.
        var rest = sorted.Where(t => t.Category != TemplateCategory.Holidays && !t.IsBlank).Select(t => t.Id).ToList();
        var usual = TemplateLibrary.BuiltIn().Where(t => t.Category != TemplateCategory.Holidays && !t.IsBlank).Select(t => t.Id).ToList();
        Assert.Equal(usual, rest);
        // Out of season (Easter) after the everyday templates.
        int easter = sorted.ToList().FindIndex(t => t.Holiday == Holiday.Easter);
        Assert.True(easter > sorted.ToList().FindIndex(t => t.Id == "builtin:freezer"));
    }

    [Fact]
    public void In_march_easter_comes_first_and_the_holidays_group_goes_by_date()
    {
        var today = new DateTime(2027, 3, 10);
        Assert.Equal(Holiday.Easter, TemplateLibrary.SortForSeason(TemplateLibrary.BuiltIn(), today)[1].Holiday);

        var group = TemplateLibrary.SortForSeason(
            TemplateLibrary.Filter(TemplateLibrary.BuiltIn(), TemplateCategory.Holidays, null), today, byDate: true);
        var dated = group.Where(t => t.Holiday is not null).Select(t => Holidays.DaysUntil(t.Holiday!.Value, today)).ToList();
        Assert.Equal(dated.Order().ToList(), dated);                         // soonest first
        Assert.All(group.SkipWhile(t => t.IsBlank || t.Holiday is not null), t => Assert.Null(t.Holiday)); // birthdays etc. last
    }

    [Fact]
    public void National_day_is_norwegian_and_thanksgiving_english()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("nb");
        var nb = TemplateLibrary.BuiltIn().Select(t => t.Id).ToList();
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        var en = TemplateLibrary.BuiltIn().Select(t => t.Id).ToList();

        Assert.Contains("builtin:nationalday", nb);
        Assert.DoesNotContain("builtin:thanksgiving", nb);
        Assert.Contains("builtin:thanksgiving", en);
        Assert.DoesNotContain("builtin:nationalday", en);
    }

    [Fact]
    public void Holiday_templates_carry_their_motif_as_a_crisp_picture()
    {
        var gift = TemplateLibrary.BuiltIn().Single(t => t.Id == "builtin:giftblank").Document!;
        Assert.Equal(Motifs.PictureData("gift"), gift.MainPicture!.Picture);
        Assert.False(gift.MainPicture.Dither);
    }
}
