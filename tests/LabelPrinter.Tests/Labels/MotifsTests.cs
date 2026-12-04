using System.Globalization;

namespace LabelPrinter.Tests;

/// <summary>The motifs: every one is embedded, has a name in every language, and prints as a crisp picture.</summary>
public class MotifsTests
{
    public static TheoryData<string> LanguageCodes => new(Localization.Languages.Select(l => l.Code));

    [Fact]
    public void Every_motif_is_embedded_and_every_embedded_motif_is_listed()
    {
        var embedded = typeof(Motifs).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith("LabelPrinter.Motifs.") && n.EndsWith(".png"))
            .Select(n => n["LabelPrinter.Motifs.".Length..^".png".Length])
            .Order().ToList();
        Assert.Equal(Motifs.Keys.Order().ToList(), embedded);
        Assert.Equal(Motifs.Keys.Length, Motifs.Keys.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(LanguageCodes))]
    public void Every_motif_has_a_name(string code)
    {
        var culture = new CultureInfo(code);
        foreach (var key in Motifs.Keys)
        {
            string resource = "Motif" + char.ToUpperInvariant(key[0]) + key[1..];
            Assert.False(string.IsNullOrWhiteSpace(Strings.ResourceManager.GetString(resource, culture)), $"{code}: {resource}");
        }
    }

    [Fact]
    public void A_motif_decodes_as_a_square_picture_and_draws_on_a_label()
    {
        using var image = Motifs.Image("gift");
        Assert.NotNull(image);
        Assert.Equal(image!.Width, image.Height);

        var doc = new LabelDocument().WithMain(new TextElement { Text = "Til Ola" }, null,
            new PictureElement { Picture = Motifs.PictureData("gift")!, Dither = false });
        using var label = LabelRenderer.Render(doc.ToScene(DateTime.Now), out var problem);
        Assert.Null(problem);
        Assert.Single(doc.ToScene(DateTime.Now).Items.OfType<ScenePicture>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_preview_draws_a_motif_smoothly_and_as_dark_as_it_prints(bool invert)
    {
        var scene = new LabelDocument { Invert = invert }
            .WithMain(new TextElement(), null, new PictureElement { Picture = Motifs.PictureData("gift")!, Dither = false })
            .ToScene(DateTime.Now);
        using var printed = LabelRenderer.Render(scene, out _);
        using var preview = LabelRenderer.Render(scene, out _, LabelRenderer.Dpi * 3, forPrinter: false);

        // Ink where the printer prints: black, or white on an inverted label.
        double ink = Share(printed, v => invert ? v > 128 : v < 128);
        double previewInk = Share(preview, v => invert ? v > 215 : v < 40);
        double grey = Share(preview, v => v is >= 40 and <= 215);
        Assert.InRange(previewInk, ink - 0.03, ink + 0.03);   // as dark (or light) as on paper
        Assert.InRange(grey, 0.001, 0.05);                     // soft edges, not jagged steps
    }

    /// <summary>The share of pixels whose brightness (0–255) passes the test.</summary>
    private static double Share(Bitmap bitmap, Func<int, bool> test)
    {
        int hits = 0;
        for (int y = 0; y < bitmap.Height; y++)
            for (int x = 0; x < bitmap.Width; x++)
            {
                var c = bitmap.GetPixel(x, y);
                if (test((c.R + c.G + c.B) / 3)) hits++;
            }
        return (double)hits / (bitmap.Width * bitmap.Height);
    }

    [Fact]
    public void An_unknown_motif_is_null()
    {
        Assert.Null(Motifs.Png("no-such-motif"));
        Assert.Null(Motifs.PictureData("no-such-motif"));
    }
}
