using ZXing;

namespace LabelPrinter.Tests;

/// <summary>
/// Codes on real labels: rendered exactly as they are sent to the printer (203 dpi, black and white),
/// then read back with ZXing's decoder. If these pass, the printed code scans.
/// </summary>
public class CodeRenderingTests
{
    private static LabelContent Label(string text, CodeType type, string data, bool rotate = false, bool border = false) =>
        new(text, "Arial", true, 14, true, StringAlignment.Center, StringAlignment.Center, 1.5f,
            Border: border, Invert: false, Rotate90: rotate, CodeType: type, CodeData: data);

    /// <summary>Reads a code from a rendered label.</summary>
    private static string? ScanLabel(Bitmap label, BarcodeFormat format)
    {
        var grey = new byte[label.Width * label.Height];
        for (int y = 0; y < label.Height; y++)
            for (int x = 0; x < label.Width; x++)
                grey[y * label.Width + x] = label.GetPixel(x, y).R;
        return BarcodeEncoderTests.Decode(grey, label.Width, label.Height, format)?.Text;
    }

    [Theory]
    [InlineData(40f, 30f, "Blåbærsyltetøy")]
    [InlineData(40f, 30f, "")]          // the code alone
    [InlineData(48f, 70f, "Hylle B12")]
    public void QR_code_on_a_label_scans(float w, float h, string text)
    {
        using var label = LabelRenderer.Render(w, h, Label(text, CodeType.QrCode, "https://example.com/hylle/b12"), out var problem);
        Assert.Null(problem);
        Assert.Equal("https://example.com/hylle/b12", ScanLabel(label, BarcodeFormat.QR_CODE));
    }

    [Fact]
    public void A_border_keeps_its_distance_from_the_code()
    {
        // The border line is black: the quiet zone must be measured from it, not from the label edge.
        using var label = LabelRenderer.Render(40, 30, Label("Hei", CodeType.QrCode, "https://example.com", border: true), out var problem);
        Assert.Null(problem);
        Assert.Equal("https://example.com", ScanLabel(label, BarcodeFormat.QR_CODE));
    }

    [Theory]
    [InlineData("Jordbærsyltetøy")]
    [InlineData("")]
    public void EAN13_on_a_40mm_label_scans(string text)
    {
        using var label = LabelRenderer.Render(40, 30, Label(text, CodeType.Ean13, "7038010069307"), out var problem);
        Assert.Null(problem);
        Assert.Equal("7038010069307", ScanLabel(label, BarcodeFormat.EAN_13));
    }

    [Fact]
    public void Code128_on_a_turned_label_scans()
    {
        using var label = LabelRenderer.Render(40, 30, Label("Lager", CodeType.Code128, "B12", rotate: true), out var problem);
        Assert.Null(problem);
        Assert.Equal("B12", ScanLabel(label, BarcodeFormat.CODE_128)); // only 30 mm across: short codes only
    }

    [Fact]
    public void Too_long_a_barcode_is_reported_not_squeezed()
    {
        using var label = LabelRenderer.Render(40, 30,
            Label("", CodeType.Code128, "THIS-TEXT-IS-FAR-TOO-LONG-FOR-A-40MM-LABEL"), out var problem);
        Assert.Equal(Strings.CodeDoesNotFit, problem);
    }

    [Fact]
    public void Invalid_data_is_reported_and_the_text_still_drawn()
    {
        using var label = LabelRenderer.Render(40, 30, Label("Tekst", CodeType.Ean13, "123"), out var problem);
        Assert.Equal(Strings.CodeEanDigits, problem);
        Assert.True(LabelRendererTests.InkCount(label) > 0, "the text should still be on the label");
    }

    [Fact]
    public void Modules_are_whole_printer_dots_and_the_quiet_zone_is_kept()
    {
        var (m, _) = BarcodeEncoder.Encode(CodeType.QrCode, "https://example.com");
        var canvas = new Size(320, 240); // 40 x 30 mm
        int pad = 12;                      // 1.5 mm

        var l = LabelRenderer.LayoutCode(m!, CodeType.QrCode, canvas, pad, hasText: true)!.Value;

        Assert.True(l.Module >= LabelRenderer.MinModuleDots);
        Assert.Equal(m!.Width * l.Module, l.Code.Width);
        int quiet = BarcodeEncoder.QuietZoneModules(CodeType.QrCode) * l.Module;
        Assert.True(l.Code.Left >= quiet && l.Code.Top >= quiet && canvas.Height - l.Code.Bottom >= quiet);
        Assert.True(l.Text.Left - l.Code.Right >= quiet, "text must stay clear of the code");
    }

    [Fact]
    public void The_preview_shows_the_same_layout_as_the_printout()
    {
        var content = Label("Hei", CodeType.QrCode, "https://example.com");
        using var print = LabelRenderer.Render(40, 30, content);
        using var preview = LabelRenderer.Render(40, 30, content, LabelRenderer.Dpi * 2, forPrinter: false);

        // Same code position, at twice the resolution.
        static int FirstInkX(Bitmap b, int y) { for (int x = 0; x < b.Width; x++) if (b.GetPixel(x, y).R < 128) return x; return -1; }
        int y = print.Height / 2;
        Assert.InRange(FirstInkX(preview, y * 2), FirstInkX(print, y) * 2 - 2, FirstInkX(print, y) * 2 + 2);
    }
}
