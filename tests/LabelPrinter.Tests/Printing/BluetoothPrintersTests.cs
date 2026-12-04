namespace LabelPrinter.Tests;

/// <summary>Bluetooth addresses as stored in the settings and shown to the user.</summary>
public class BluetoothPrintersTests
{
    [Fact]
    public void Address_is_written_as_Windows_shows_it() =>
        Assert.Equal("95:4A:DE:51:3B:1F", BluetoothPrinters.FormatAddress(0x954ADE513B1F));

    [Theory]
    [InlineData("95:4a:de:51:3b:1f")]   // as Windows' device search reports it
    [InlineData("95-4A-DE-51-3B-1F")]
    [InlineData("954ADE513B1F")]
    public void Address_is_read_back_in_any_common_form(string text)
    {
        Assert.True(BluetoothPrinters.TryParseAddress(text, out ulong address));
        Assert.Equal(0x954ADE513B1Ful, address);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("95:4A:DE:51:3B")]      // too short
    [InlineData("ZZ:4A:DE:51:3B:1F")]   // not hex
    public void A_damaged_address_is_refused(string? text) =>
        Assert.False(BluetoothPrinters.TryParseAddress(text, out _));

    [Fact]
    public void Usb_is_the_default_port()
    {
        Assert.False(default(PrinterPort).IsBluetooth);
        Assert.True(new PrinterPort(0x954ADE513B1F).IsBluetooth);
    }
}
