using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LabelPrinter.Tests;

/// <summary>
/// Labels drawn as they were before the label became a set of movable elements, kept as reference pictures
/// in <c>Golden/</c>: text alone and aligned, borders, inverted, turned a quarter, QR codes and barcodes
/// with and without text, motifs and photos, for the printer and for the smooth preview. Every one must
/// still draw the same, so labels saved before keep their look. To make the pictures again (only after a
/// change in looks that is meant), run the tests with <c>LABELPRINTER_WRITE_GOLDEN=1</c> and look at them.
/// </summary>
public sealed class GoldenRenderTests
{
    /// <summary>One reference label: a name, its size, what it shows, and printer or preview drawing.</summary>
    public sealed record Case(string Name, float WidthMm, float HeightMm, LabelContent Content, bool Preview = false)
    {
        public override string ToString() => Name;
    }

    private static LabelContent Text(string text = "Blåbærsyltetøy\n2026", int h = 1, int v = 1, bool autoFit = true,
        float sizePt = 14, bool bold = true, float padding = 1.5f, bool border = false, bool invert = false,
        bool rotate = false, CodeType code = CodeType.None, string? data = null, Image? picture = null, bool dither = false) =>
        new(text, "Arial", bold, sizePt, autoFit, (StringAlignment)h, (StringAlignment)v, padding, border, invert, rotate,
            code, data, picture, dither);

    private static Bitmap Motif(string key) => Motifs.Image(key)!;

    /// <summary>A soft grey gradient with a dark disc: a stand-in for a photo, the same every run.</summary>
    private static Bitmap Photo()
    {
        var bmp = new Bitmap(120, 90);
        using var g = Graphics.FromImage(bmp);
        using var brush = new LinearGradientBrush(new Rectangle(0, 0, 120, 90), Color.White, Color.DimGray, 30f);
        g.FillRectangle(brush, 0, 0, 120, 90);
        g.FillEllipse(Brushes.Black, 40, 20, 45, 45);
        return bmp;
    }

    public static TheoryData<Case> Cases() =>
    [
        new Case("text", 40, 30, Text()),
        new Case("text-left-top", 40, 30, Text(h: 0, v: 0, bold: false)),
        new Case("text-right-bottom-fixed", 40, 30, Text("Høyre\nnede", h: 2, v: 2, autoFit: false, sizePt: 12)),
        new Case("text-border", 40, 30, Text(border: true)),
        new Case("text-border-nopad", 40, 30, Text(border: true, padding: 0)),
        new Case("text-invert", 40, 30, Text(invert: true)),
        new Case("text-rotate", 40, 30, Text("Langs etiketten", rotate: true)),
        new Case("text-tall", 30, 60, Text("Høy\netikett\nher")),
        new Case("qr-text", 40, 30, Text("Wi-Fi\nHjemme", code: CodeType.QrCode, data: "WIFI:T:WPA;S:Hjemme;P:hemmelig;;")),
        new Case("qr-alone", 40, 30, Text("", code: CodeType.QrCode, data: "https://example.com")),
        new Case("qr-rotate-border", 50, 30, Text("Snudd", rotate: true, border: true, code: CodeType.QrCode, data: "ABC")),
        new Case("qr-invert", 40, 30, Text("Mørk", invert: true, code: CodeType.QrCode, data: "ABC-123")),
        new Case("code128-text", 40, 30, Text("INV-0001", code: CodeType.Code128, data: "INV-0001")),
        new Case("code128-alone", 50, 30, Text("", code: CodeType.Code128, data: "HELLO-123")),
        new Case("ean-text", 50, 30, Text("Produkt", code: CodeType.Ean13, data: "5901234123457")),
        new Case("motif-text", 40, 30, Text("Til Ola\nFra Kari", picture: Motif("gift"))),
        new Case("motif-alone", 40, 30, Text("", picture: Motif("tree"))),
        new Case("photo-text", 40, 30, Text("Bilde", picture: Photo(), dither: true)),
        new Case("motif-qr-text", 50, 30, Text("Alt\nsammen", code: CodeType.QrCode, data: "X", picture: Motif("star"))),
        new Case("motif-rotate-invert", 40, 30, Text("Snudd", rotate: true, invert: true, picture: Motif("heart"))),
        new Case("preview-text", 40, 30, Text(), Preview: true),
        new Case("preview-qr-motif", 50, 30, Text("God jul", code: CodeType.QrCode, data: "X", picture: Motif("tree")), Preview: true),
        new Case("preview-rotate-code128", 40, 30, Text("Strek", rotate: true, code: CodeType.Code128, data: "A1"), Preview: true),
    ];

    [Theory]
    [MemberData(nameof(Cases))]
    public void Every_label_draws_as_before(Case c)
    {
        using var drawn = Draw(c);
        string file = Path.Combine(GoldenFolder(), c.Name + ".png");
        if (Environment.GetEnvironmentVariable("LABELPRINTER_WRITE_GOLDEN") == "1")
        {
            Directory.CreateDirectory(GoldenFolder());
            drawn.Save(file, ImageFormat.Png);
            return;
        }

        Assert.True(File.Exists(file), $"No reference picture {file}: run once with LABELPRINTER_WRITE_GOLDEN=1.");
        using var golden = new Bitmap(file);
        Assert.Equal(golden.Size, drawn.Size);
        // At most a few dots may differ at letter edges. Turned labels and the preview a little more: turned
        // text is now drawn turned (before, the whole label was drawn and then turned), and the preview's text
        // box lies on printer dots, which moves letters by under a screen pixel. Codes draw dot for dot.
        double differing = Differing(golden, drawn, c.Preview ? 48 : 0);
        double allowed = c.Preview || c.Content.Rotate90 ? 0.015 : 0.002;
        if (Environment.GetEnvironmentVariable("LABELPRINTER_GOLDEN_OUT") is { Length: > 0 } outDir)
            drawn.Save(Path.Combine(outDir, c.Name + ".png"), ImageFormat.Png); // to look at a difference
        Assert.True(differing <= allowed, $"{c.Name}: {differing:P2} of the pixels differ.");
    }

    private static Bitmap Draw(Case c)
    {
        try
        {
            return c.Preview
                ? LabelRenderer.Render(c.WidthMm, c.HeightMm, c.Content, LabelRenderer.Dpi * 2, forPrinter: false)
                : LabelRenderer.Render(c.WidthMm, c.HeightMm, c.Content);
        }
        finally
        {
            c.Content.Picture?.Dispose();
        }
    }

    /// <summary>The share of pixels whose brightness differs by more than <paramref name="tolerance"/>.</summary>
    private static double Differing(Bitmap a, Bitmap b, int tolerance)
    {
        int count = 0;
        for (int y = 0; y < a.Height; y++)
            for (int x = 0; x < a.Width; x++)
            {
                Color p = a.GetPixel(x, y), q = b.GetPixel(x, y);
                if (Math.Abs((p.R + p.G + p.B) - (q.R + q.G + q.B)) / 3 > tolerance) count++;
            }
        return (double)count / (a.Width * a.Height);
    }

    /// <summary>The Golden folder next to this file in the source tree (found from the test's output folder).</summary>
    private static string GoldenFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "LabelPrinter.Tests.csproj"))) dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("LabelPrinter.Tests.csproj"), "Labels", "Golden");
    }
}
