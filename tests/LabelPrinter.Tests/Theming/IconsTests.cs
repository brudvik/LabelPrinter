using System.Reflection;

namespace LabelPrinter.Tests;

/// <summary>The embedded Fluent icon fonts and the theme helpers that the look depends on.</summary>
public class IconsTests
{
    public static TheoryData<string> AllIcons()
    {
        var data = new TheoryData<string>();
        foreach (var field in typeof(Icons).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(IconGlyph)))
            data.Add(field.Name);
        return data;
    }

    private static IconGlyph Glyph(string name) =>
        (IconGlyph)typeof(Icons).GetField(name, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

    /// <summary>Counts pixels with any ink: a code point missing from the cut-down font draws nothing.</summary>
    private static int Ink(Bitmap bmp)
    {
        int n = 0;
        for (int y = 0; y < bmp.Height; y++)
            for (int x = 0; x < bmp.Width; x++)
                if (bmp.GetPixel(x, y).A > 60) n++;
        return n;
    }

    [Theory]
    [MemberData(nameof(AllIcons))]
    public void Every_icon_is_in_both_fonts(string name)
    {
        using var regular = Icons.Render(Glyph(name), 32, Color.Black);
        using var filled = Icons.Render(Glyph(name), 32, Color.Black, filled: true);
        Assert.True(Ink(regular) > 10, $"{name}: nothing drawn from the regular font");
        Assert.True(Ink(filled) > 10, $"{name}: nothing drawn from the filled font");
    }

    [Fact]
    public void Icons_stay_inside_their_square()
    {
        // The em square is placed on the bitmap, so an icon touches neither the top nor the bottom edge
        // by more than a sliver (the 20 px designs keep a margin).
        using var bmp = Icons.Render(Icons.Print, 40, Color.Black);
        int top = Enumerable.Range(0, bmp.Width).Count(x => bmp.GetPixel(x, 0).A > 60);
        int bottom = Enumerable.Range(0, bmp.Width).Count(x => bmp.GetPixel(x, bmp.Height - 1).A > 60);
        Assert.True(top < 4 && bottom < 4, $"top {top}, bottom {bottom}");
        Assert.True(Ink(bmp) > 200);
    }

    [Fact]
    public void A_filled_icon_has_more_ink_than_its_outline()
    {
        using var regular = Icons.Render(Icons.Bold, 32, Color.Black);
        using var filled = Icons.Render(Icons.Bold, 32, Color.Black, filled: true);
        Assert.True(Ink(filled) > Ink(regular));
    }

    [Theory]
    [InlineData(100, "Battery10")]
    [InlineData(80, "Battery8")]
    [InlineData(55, "Battery6")]
    [InlineData(35, "Battery4")]
    [InlineData(12, "Battery2")]
    [InlineData(3, "Battery0")]
    public void Battery_icon_follows_the_charge(int percent, string expected) =>
        Assert.Equal(Glyph(expected), Icons.Battery(percent));

    [Theory]
    [InlineData(0x4C, 0x4A, 0x48, true)]    // Windows' "steel" grey accent
    [InlineData(0x80, 0x80, 0x80, true)]
    [InlineData(0x00, 0x78, 0xD4, false)]   // default blue
    [InlineData(0xE8, 0x11, 0x23, false)]   // red
    [InlineData(0x10, 0x7C, 0x10, false)]   // green
    public void Grey_accents_are_recognised(int r, int g, int b, bool grey) =>
        Assert.Equal(grey, Theme.IsGrey(Color.FromArgb(r, g, b)));

    [Fact]
    public void Rounded_rectangle_falls_back_to_a_plain_one_when_too_small()
    {
        using var path = Theme.RoundedRect(new RectangleF(0, 0, 10, 0.2f), 4);
        Assert.Equal(4, path.PointCount);
    }
}
