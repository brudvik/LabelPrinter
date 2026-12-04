namespace LabelPrinter.Tests;

/// <summary>
/// Parsing of the printer's status replies. The byte sequences are what a real M110S
/// (firmware 2.2.6) sent back over USB.
/// </summary>
public class PrinterStatusTests
{
    private static PrinterState Parse(string hex) => PrinterStatus.Parse(Convert.FromHexString(hex));

    [Fact]
    public void All_replies_from_a_printer_that_is_on()
    {
        // battery 100 %, labels in, lid closed, firmware 2.2.6
        var s = Parse("1A0464" + "1A0689" + "1A0598" + "1A07020206");

        Assert.Equal(PrinterPower.On, s.Power);
        Assert.Equal(100, s.BatteryPercent);
        Assert.True(s.PaperOk);
        Assert.False(s.CoverOpen);
        Assert.Equal("2.2.6", s.Firmware);
    }

    [Fact]
    public void Lid_open_also_reports_no_labels()
    {
        var s = Parse("1A0688" + "1A0599");

        Assert.Equal(PrinterPower.On, s.Power);
        Assert.True(s.CoverOpen);
        Assert.False(s.PaperOk);
    }

    [Fact]
    public void No_reply_means_off()
    {
        Assert.Equal(PrinterPower.Off, Parse("").Power);
    }

    [Fact]
    public void An_echo_of_the_query_is_not_an_answer()
    {
        // Switched off, the printer once echoed the battery query plus two stray bytes.
        Assert.Equal(PrinterPower.Off, Parse("1F1108B26F").Power);
    }

    [Fact]
    public void Echoes_mixed_with_replies_are_skipped()
    {
        var s = Parse("1F1111" + "1A0464" + "1F1107");

        Assert.Equal(PrinterPower.On, s.Power);
        Assert.Equal(100, s.BatteryPercent);
    }

    [Fact]
    public void A_reply_cut_off_at_the_end_is_ignored()
    {
        var s = Parse("1A0464" + "1A07");   // firmware reply incomplete

        Assert.Equal(100, s.BatteryPercent);
        Assert.Null(s.Firmware);
    }

    [Fact]
    public void Unknown_codes_leave_the_value_unknown()
    {
        var s = Parse("1A0612" + "1A0577");

        Assert.Equal(PrinterPower.On, s.Power);
        Assert.Null(s.PaperOk);
        Assert.Null(s.CoverOpen);
    }

    [Fact]
    public void Battery_above_100_is_capped()
    {
        Assert.Equal(100, Parse("1A04FF").BatteryPercent);
    }
}
