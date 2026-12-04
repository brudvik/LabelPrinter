namespace LabelPrinter;

/// <summary>The holidays the holiday templates belong to, for showing the coming one's templates first.</summary>
public enum Holiday
{
    Christmas,
    NewYear,
    Valentine,
    Easter,
    NationalDay,
    Halloween,
    Thanksgiving,
}

/// <summary>
/// When each holiday is, and whether it is "in season": close enough that its templates belong at the top
/// of the template picker (Christmas from early November, Easter five weeks ahead, and so on).
/// </summary>
public static class Holidays
{
    /// <summary>The holiday's next day, from <paramref name="today"/> (today itself counts).</summary>
    public static DateTime Next(Holiday holiday, DateTime today)
    {
        today = today.Date;
        var thisYear = On(holiday, today.Year);
        return thisYear >= today ? thisYear : On(holiday, today.Year + 1);
    }

    /// <summary>Days until the holiday's next day (0 on the day itself).</summary>
    public static int DaysUntil(Holiday holiday, DateTime today) => (Next(holiday, today) - today.Date).Days;

    /// <summary>True when the holiday is near enough that people are making its labels now.</summary>
    public static bool InSeason(Holiday holiday, DateTime today) => DaysUntil(holiday, today) <= Lead(holiday);

    /// <summary>How many days ahead a holiday's labels are made: Christmas gifts are wrapped weeks ahead.</summary>
    private static int Lead(Holiday holiday) => holiday switch
    {
        Holiday.Christmas => 50,  // from early November
        Holiday.Easter => 35,
        Holiday.NewYear => 10,
        _ => 21,
    };

    /// <summary>The holiday's day in a given year (Christmas Eve, as Norway celebrates it, for Christmas).</summary>
    public static DateTime On(Holiday holiday, int year) => holiday switch
    {
        Holiday.Christmas => new DateTime(year, 12, 24),
        Holiday.NewYear => new DateTime(year, 12, 31),
        Holiday.Valentine => new DateTime(year, 2, 14),
        Holiday.Easter => EasterSunday(year),
        Holiday.NationalDay => new DateTime(year, 5, 17),
        Holiday.Halloween => new DateTime(year, 10, 31),
        Holiday.Thanksgiving => FourthThursdayOfNovember(year),
        _ => throw new ArgumentOutOfRangeException(nameof(holiday)),
    };

    /// <summary>Easter Sunday in the Gregorian calendar (the anonymous Gregorian algorithm, "Computus").</summary>
    public static DateTime EasterSunday(int year)
    {
        int a = year % 19, b = year / 100, c = year % 100;
        int d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
        int h = (19 * a + b - d - g + 15) % 30;
        int i = c / 4, k = c % 4;
        int l = (32 + 2 * e + 2 * i - h - k) % 7;
        int m = (a + 11 * h + 22 * l) / 451;
        int month = (h + l - 7 * m + 114) / 31;
        int day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateTime(year, month, day);
    }

    /// <summary>Thanksgiving in the United States: the fourth Thursday of November.</summary>
    private static DateTime FourthThursdayOfNovember(int year)
    {
        var first = new DateTime(year, 11, 1);
        int toThursday = ((int)DayOfWeek.Thursday - (int)first.DayOfWeek + 7) % 7;
        return first.AddDays(toThursday + 21);
    }
}
