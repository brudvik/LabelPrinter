namespace LabelPrinter.Tests;

/// <summary>Italic, underlined and spaced text: drawn as set, fitted in its box, and kept in the file.</summary>
public class TextStyleTests
{
    private static Rectangle Ink(SceneText text)
    {
        using var bmp = LabelRenderer.Render(new LabelScene(60, 30, Invert: false, Border: false, [text]), out _);
        int l = int.MaxValue, t = int.MaxValue, r = -1, b = -1;
        for (int y = 0; y < bmp.Height; y++)
            for (int x = 0; x < bmp.Width; x++)
                if (bmp.GetPixel(x, y).R < 128) { l = Math.Min(l, x); t = Math.Min(t, y); r = Math.Max(r, x); b = Math.Max(b, y); }
        return r < 0 ? Rectangle.Empty : Rectangle.FromLTRB(l, t, r + 1, b + 1);
    }

    private static SceneText Text(string text, bool autoFit = false, float line = 1, float letter = 0, bool underline = false) =>
        new(new RectangleF(2, 2, 56, 26), 0, text, "Arial", Bold: false, FontSizePt: 12, autoFit,
            StringAlignment.Near, StringAlignment.Near, Underline: underline, LineSpacing: line, LetterSpacing: letter);

    [Fact]
    public void Letter_spacing_spreads_a_line_by_the_gaps_between_its_letters()
    {
        var plain = Ink(Text("HHHH"));
        var spread = Ink(Text("HHHH", letter: 50));
        // Three gaps of half the font size (12 pt = 12/72 in at 203 dpi), give or take a dot each.
        float gap = 0.5f * 12 / 72f * LabelRenderer.Dpi;
        Assert.InRange(spread.Width - plain.Width, 3 * gap - 4, 3 * gap + 4);
    }

    [Fact]
    public void Line_spacing_moves_the_lines_apart()
    {
        var plain = Ink(Text("H\nH"));
        var wide = Ink(Text("H\nH", line: 2));
        Assert.True(wide.Height > plain.Height * 1.5, $"plain {plain}, wide {wide}");
    }

    [Fact]
    public void Spaced_text_that_fits_itself_still_stays_in_its_box()
    {
        var ink = Ink(Text("Hello\nworld", autoFit: true, line: 1.5f, letter: 30, underline: true));
        int dots(float mm) => LabelRenderer.MmToDots(mm);
        Assert.True(ink.Left >= dots(2) - 1 && ink.Top >= dots(2) - 1 && ink.Right <= dots(58) + 1 && ink.Bottom <= dots(28) + 1, $"ink {ink}");
        Assert.True(ink.Height > dots(18), $"too small: {ink}"); // it grew to fill the box
    }

    [Fact]
    public void Spaced_text_at_its_own_size_wraps_and_stays_in_its_box()
    {
        var box = new RectangleF(5, 2, 20, 26);
        var text = new SceneText(box, 0, "En lang setning som ikke får plass på én linje", "Arial", Bold: false,
            FontSizePt: 10, AutoFit: false, StringAlignment.Near, StringAlignment.Near, LineSpacing: 1.2f, LetterSpacing: 5);
        var ink = Ink(text);
        int dots(float mm) => LabelRenderer.MmToDots(mm);
        Assert.True(ink.Left >= dots(5) - 1 && ink.Right <= dots(25) + 1, $"ink {ink}");
        Assert.True(ink.Height > dots(8), $"not wrapped onto several lines: {ink}");
    }

    [Fact]
    public void An_underline_adds_ink_under_the_letters()
    {
        Assert.True(Ink(Text("HH", underline: true)).Bottom > Ink(Text("HH")).Bottom);
        Assert.True(Ink(Text("HH", underline: true, letter: 20)).Bottom > Ink(Text("HH", letter: 20)).Bottom);
    }

    [Fact]
    public void White_on_black_fills_the_box_with_ink_and_leaves_the_letters_as_paper()
    {
        var box = new RectangleF(10, 5, 30, 12);
        var text = new SceneText(box, 0, "HI", "Arial", Bold: true, FontSizePt: 12, AutoFit: true,
            StringAlignment.Center, StringAlignment.Center, Inverted: true);
        using var bmp = LabelRenderer.Render(new LabelScene(60, 30, Invert: false, Border: false, [text]), out _);
        int dots(float mm) => LabelRenderer.MmToDots(mm);
        Assert.True(bmp.GetPixel(dots(11), dots(6)).R < 128, "the box's corner is ink");
        Assert.True(bmp.GetPixel(dots(5), dots(3)).R > 128, "outside the box is paper");
        int paper = 0;
        for (int x = dots(12); x < dots(38); x++)
            if (bmp.GetPixel(x, dots(11)).R > 128) paper++;
        Assert.True(paper > 10, "the letters across the middle are paper");
    }

    [Fact]
    public void The_style_is_kept_in_the_file_and_left_out_when_plain()
    {
        var styled = new TextElement { Text = "a", Italic = true, Underline = true, LineSpacing = 1.4m, LetterSpacing = 10, Inverted = true };
        string json = ElementClipboard.Write([styled, new TextElement { Text = "b" }]);
        var back = (TextElement)ElementClipboard.Read(json)![0];
        Assert.Equal(styled with { }, back with { Group = back.Group });
        Assert.Equal(1, json.Split("Italic").Length - 1);
        Assert.Equal(1, json.Split("LetterSpacing").Length - 1);
    }
}
