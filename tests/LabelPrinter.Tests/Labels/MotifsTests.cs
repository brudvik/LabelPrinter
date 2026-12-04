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

        var content = new LabelDocument { Text = "Til Ola", Picture = Motifs.PictureData("gift"), PictureDither = false }
            .ToContent(DateTime.Now);
        using var label = LabelRenderer.Render(40, 30, content, out var problem);
        Assert.Null(problem);
        content.Picture?.Dispose();
    }

    [Fact]
    public void An_unknown_motif_is_null()
    {
        Assert.Null(Motifs.Png("no-such-motif"));
        Assert.Null(Motifs.PictureData("no-such-motif"));
    }
}
