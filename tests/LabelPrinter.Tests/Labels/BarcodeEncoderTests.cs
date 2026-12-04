using ZXing;
using ZXing.Common;

namespace LabelPrinter.Tests;

/// <summary>
/// Codes must scan: each test encodes, draws the modules, and reads the result back with ZXing's decoder.
/// </summary>
public class BarcodeEncoderTests
{
    /// <summary>
    /// Draws a code as a grey-scale image (4 pixels per module, with a quiet zone) and decodes it,
    /// as a scanner would.
    /// </summary>
    internal static Result? Scan(BarcodeMatrix m, BarcodeFormat format)
    {
        const int Scale = 4;
        int quiet = (m.IsLinear ? 10 : 4) * Scale;
        int w = m.Width * Scale + 2 * quiet;
        int h = m.IsLinear ? 60 : m.Height * Scale + 2 * quiet;
        var pixels = new byte[w * h];
        Array.Fill(pixels, (byte)255);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int mx = (x - quiet) / Scale, my = m.IsLinear ? 0 : (y - quiet) / Scale;
                if (x >= quiet && mx < m.Width && (m.IsLinear || (y >= quiet && my < m.Height)) && m[mx, my])
                    pixels[y * w + x] = 0;
            }
        return Decode(pixels, w, h, format);
    }

    /// <summary>Decodes an 8-bit grey image (0 = black) with ZXing, trying hard.</summary>
    internal static Result? Decode(byte[] grey, int w, int h, BarcodeFormat format)
    {
        var source = new RGBLuminanceSource(grey, w, h, RGBLuminanceSource.BitmapFormat.Gray8);
        var hints = new Dictionary<DecodeHintType, object>
        {
            [DecodeHintType.POSSIBLE_FORMATS] = new List<BarcodeFormat> { format },
            [DecodeHintType.TRY_HARDER] = true,
        };
        return new MultiFormatReader().decode(new BinaryBitmap(new HybridBinarizer(source)), hints);
    }

    [Theory]
    [InlineData("https://www.clasohlson.com/no/")]
    [InlineData("Blåbærsyltetøy, juli 2026")]       // æøå in ISO-8859-1
    [InlineData("Ελληνικά and emoji ☕")]            // needs UTF-8
    public void QR_code_scans_back_to_the_same_text(string text)
    {
        var (m, error) = BarcodeEncoder.Encode(CodeType.QrCode, text);
        Assert.Null(error);
        Assert.NotNull(m);
        Assert.False(m.IsLinear);
        Assert.Equal(m.Width, m.Height);
        Assert.Equal(text, Scan(m, BarcodeFormat.QR_CODE)?.Text);
    }

    [Fact]
    public void Code128_scans_back_and_is_trimmed_to_its_bars()
    {
        var (m, error) = BarcodeEncoder.Encode(CodeType.Code128, "HYLLE-B12");
        Assert.Null(error);
        Assert.True(m!.IsLinear);
        Assert.True(m[0, 0] && m[m.Width - 1, 0], "the pattern should start and end with a bar");
        Assert.Equal("HYLLE-B12", m.HumanReadable);
        Assert.Equal("HYLLE-B12", Scan(m, BarcodeFormat.CODE_128)?.Text);
    }

    [Fact]
    public void Code128_refuses_norwegian_letters()
    {
        var (m, error) = BarcodeEncoder.Encode(CodeType.Code128, "Blåbær");
        Assert.Null(m);
        Assert.Equal(Strings.CodeAsciiOnly, error);
    }

    [Theory]
    [InlineData("590123412345", "5901234123457")]   // 12 digits: check digit added
    [InlineData("5901234123457", "5901234123457")]  // 13 digits with the right check digit
    [InlineData("7038010069307", "7038010069307")]  // a Norwegian product number
    public void Ean13_scans_back_with_its_check_digit(string input, string expected)
    {
        var (m, error) = BarcodeEncoder.Encode(CodeType.Ean13, input);
        Assert.Null(error);
        Assert.Equal(expected, m!.HumanReadable);
        Assert.Equal(expected, Scan(m, BarcodeFormat.EAN_13)?.Text);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("59012341234AB")]
    public void Ean13_needs_12_or_13_digits(string input) =>
        Assert.Equal(Strings.CodeEanDigits, BarcodeEncoder.Encode(CodeType.Ean13, input).Error);

    [Fact]
    public void Ean13_names_the_right_check_digit()
    {
        var (_, error) = BarcodeEncoder.Encode(CodeType.Ean13, "5901234123450");
        Assert.Equal(string.Format(Strings.CodeEanCheckDigit, '7'), error);
    }

    [Theory]
    [InlineData(CodeType.None, "anything")]
    [InlineData(CodeType.QrCode, "")]
    [InlineData(CodeType.Ean13, "   ")]
    public void No_type_or_no_data_means_no_code_and_no_error(CodeType type, string data) =>
        Assert.Equal((null, null), BarcodeEncoder.Encode(type, data));
}
