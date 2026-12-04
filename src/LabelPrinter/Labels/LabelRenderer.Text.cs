using System.Drawing.Text;
using System.Globalization;

namespace LabelPrinter;

/// <summary>
/// The part of the renderer that draws text: as large as fits in its box or at its own size, aligned, in
/// bold, italic and underlined as set, and with its own line and letter spacing. Text with ordinary spacing
/// is drawn by GDI+ in one go, as it always was (so labels made before look the same); text with spacing of
/// its own is laid out here line by line, and letter by letter when the letters are spread.
/// </summary>
public static partial class LabelRenderer
{
    /// <summary>The font style a text is drawn in.</summary>
    private static FontStyle StyleOf(SceneText t) =>
        (t.Bold ? FontStyle.Bold : 0) | (t.Italic ? FontStyle.Italic : 0) | (t.Underline ? FontStyle.Underline : 0);

    /// <summary>Whether the text needs the layout here, or GDI+ draws it as it is.</summary>
    private static bool Spaced(SceneText t) => Math.Abs(t.LineSpacing - 1) > 0.001f || Math.Abs(t.LetterSpacing) > 0.001f;

    /// <summary>The text in its box (pixels): as large as fits, or at its own size, aligned as set.</summary>
    private static void DrawText(Graphics g, SceneText t, RectangleF area, Color fg)
    {
        if (string.IsNullOrEmpty(t.Text) || area.Width <= 4 || area.Height <= 4) return;
        using var fmt = new StringFormat { Alignment = t.HAlign, LineAlignment = t.VAlign, Trimming = StringTrimming.None };
        float sizePt = t.AutoFit ? FindFittingSize(g, t.Text, t, area, fmt) : t.FontSizePt;
        using var brush = new SolidBrush(fg);
        if (!Spaced(t))
        {
            using var font = CreateFont(t.FontFamily, sizePt, StyleOf(t));
            g.DrawString(t.Text, font, brush, area, fmt);
            return;
        }
        // The underline is drawn along each line, so it runs under the gaps between spread letters too.
        using var plain = CreateFont(t.FontFamily, sizePt, StyleOf(t) & ~FontStyle.Underline);
        float spread = LetterGap(g, plain, t);
        // At its own size the text wraps at the box's width, as GDI+ wraps it; fitted, it shrinks instead.
        var lines = t.AutoFit ? Lines(t.Text) : Wrap(g, Lines(t.Text), plain, spread, area.Width);
        var size = MeasureSpaced(g, lines, plain, t);
        float lineStep = plain.GetHeight(g) * t.LineSpacing;
        float y = area.Y + Offset(t.VAlign, area.Height, size.Height);
        // Kept inside its box, as GDI+ keeps unspaced text.
        var clip = g.Clip;
        g.IntersectClip(area);
        foreach (string line in lines)
        {
            float width = LineWidth(g, line, plain, spread);
            float x = area.X + Offset(t.HAlign, area.Width, width);
            DrawLetters(g, line, plain, brush, x, y, spread);
            if (t.Underline && line.Length > 0)
            {
                float em = EmPixels(g, plain);
                float ascent = em * plain.FontFamily.GetCellAscent(plain.Style) / plain.FontFamily.GetEmHeight(plain.Style);
                using var pen = new Pen(fg, Math.Max(1, em * 0.06f));
                float under = y + ascent + em * 0.1f;
                g.DrawLine(pen, x, under, x + width, under);
            }
            y += lineStep;
        }
        g.Clip = clip;
        clip.Dispose();
    }

    /// <summary>
    /// The text the other way round in its own box: the box filled with ink and the letters left as paper,
    /// kept a little in from the box's edges (0.6 mm, less in a thin box) so they do not touch them.
    /// </summary>
    private static void DrawTextOnBlack(Graphics g, SceneText t, RectangleF area, Color fg, float pixelsPerMm)
    {
        using (var ink = new SolidBrush(fg)) g.FillRectangle(ink, area);
        float inset = Math.Min(0.6f * pixelsPerMm, Math.Min(area.Width, area.Height) / 8);
        var inner = RectangleF.Inflate(area, -inset, -inset);
        var paper = fg.GetBrightness() < 0.5f ? Color.White : Color.Black;
        DrawText(g, t, inner, paper);
    }

    /// <summary>
    /// The lines broken at spaces so each fits <paramref name="width"/> (spacing counted); a word longer than
    /// the width stays whole on its own line (and is cut at the box's edge), as GDI+ does with a long word.
    /// </summary>
    private static string[] Wrap(Graphics g, string[] lines, Font font, float spread, float width)
    {
        var wrapped = new List<string>();
        foreach (string line in lines)
        {
            string current = "";
            foreach (string word in line.Split(' '))
            {
                string tried = current.Length == 0 ? word : current + " " + word;
                if (current.Length > 0 && LineWidth(g, tried, font, spread) > width)
                {
                    wrapped.Add(current);
                    current = word;
                }
                else current = tried;
            }
            wrapped.Add(current);
        }
        return [.. wrapped];
    }

    /// <summary>
    /// The size in points a text is drawn at in its box: its own size, or as large as fits (an empty text:
    /// as large as one line would be). Used to type on the label at the size the text will have.
    /// </summary>
    public static float TextSizePt(SceneText t)
    {
        if (!t.AutoFit) return t.FontSizePt;
        float dotsPerMm = Dpi / 25.4f;
        var area = new RectangleF(0, 0, t.BoundsMm.Width * dotsPerMm, t.BoundsMm.Height * dotsPerMm);
        using var bmp = new Bitmap(1, 1);
        bmp.SetResolution(Dpi, Dpi);
        using var g = Graphics.FromImage(bmp);
        g.PageUnit = GraphicsUnit.Pixel;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        using var fmt = new StringFormat { Alignment = t.HAlign, LineAlignment = t.VAlign, Trimming = StringTrimming.None };
        string text = string.IsNullOrEmpty(t.Text) ? "Ag" : t.Text;
        return FindFittingSize(g, text, t, area, fmt);
    }

    /// <summary>Largest font size (in points) at which the text, styled and spaced as <paramref name="t"/>, fits inside the area.</summary>
    private static float FindFittingSize(Graphics g, string text, SceneText t, RectangleF area, StringFormat fmt)
    {
        var lines = Lines(text);
        bool spaced = Spaced(t);
        float lo = 4f, hi = 400f;
        for (int i = 0; i < 20; i++)
        {
            float mid = (lo + hi) / 2f;
            using var font = CreateFont(t.FontFamily, mid, StyleOf(t));
            // Measure without wrapping, so a long line shrinks instead of breaking mid-word.
            var size = spaced ? MeasureSpaced(g, lines, font, t) : g.MeasureString(text, font, new SizeF(float.MaxValue, float.MaxValue), fmt);
            if (size.Width <= area.Width && size.Height <= area.Height) lo = mid; else hi = mid;
        }
        return lo;
    }

    private static Font CreateFont(string family, float sizePt, FontStyle style)
    {
        try { return new Font(family, sizePt, style, GraphicsUnit.Point); }
        catch (ArgumentException) { return new Font(FontFamily.GenericSansSerif, sizePt, style, GraphicsUnit.Point); }
    }

    // Spaced text: measured without GDI+'s padding, trailing spaces counted, so letters sit where they are added up.
    // One per thread: the preview, a print in the background and an export can draw at once, and GDI+
    // objects must not be shared between threads.
    [ThreadStatic] private static StringFormat? _exact;

    private static StringFormat Exact => _exact ??= new StringFormat(StringFormat.GenericTypographic)
    {
        FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap,
    };

    private static string[] Lines(string text) => text.Replace("\r\n", "\n").Split('\n');

    /// <summary>The font's em in pixels of <paramref name="g"/> (its size in points at the page's resolution).</summary>
    private static float EmPixels(Graphics g, Font font) => font.SizeInPoints * g.DpiY / 72f;

    /// <summary>The extra room after each letter, in pixels: the letter spacing is a share (%) of the em.</summary>
    private static float LetterGap(Graphics g, Font font, SceneText t) => EmPixels(g, font) * t.LetterSpacing / 100f;

    /// <summary>Where a line or block of <paramref name="size"/> starts in <paramref name="room"/>, aligned near, centre or far.</summary>
    private static float Offset(StringAlignment align, float room, float size) => align switch
    {
        StringAlignment.Near => 0,
        StringAlignment.Far => room - size,
        _ => (room - size) / 2,
    };

    /// <summary>The letters of a line, as the reader sees them (a letter with its accents, an emoji, is one).</summary>
    private static List<string> Letters(string line)
    {
        var letters = new List<string>();
        var e = StringInfo.GetTextElementEnumerator(line);
        while (e.MoveNext()) letters.Add(e.GetTextElement());
        return letters;
    }

    private static float LineWidth(Graphics g, string line, Font font, float spread)
    {
        if (line.Length == 0) return 0;
        float width = g.MeasureString(line, font, PointF.Empty, Exact).Width;
        return width + spread * Math.Max(0, Letters(line).Count - 1);
    }

    /// <summary>The block of lines: its widest line, and its lines one step apart (the last a plain line high).</summary>
    private static SizeF MeasureSpaced(Graphics g, string[] lines, Font font, SceneText t)
    {
        float spread = LetterGap(g, font, t);
        float width = lines.Max(l => LineWidth(g, l, font, spread));
        float height = font.GetHeight(g) * (1 + (lines.Length - 1) * t.LineSpacing);
        return new SizeF(width, height);
    }

    /// <summary>
    /// A line from <paramref name="x"/>, each letter where the line up to it ends plus the spacing so far, so
    /// pairs that sit closer (kerning) still do.
    /// </summary>
    private static void DrawLetters(Graphics g, string line, Font font, Brush brush, float x, float y, float spread)
    {
        if (Math.Abs(spread) < 0.01f)
        {
            g.DrawString(line, font, brush, x, y, Exact);
            return;
        }
        var letters = Letters(line);
        string before = "";
        for (int i = 0; i < letters.Count; i++)
        {
            float at = before.Length == 0 ? 0 : g.MeasureString(before, font, PointF.Empty, Exact).Width;
            g.DrawString(letters[i], font, brush, x + at + spread * i, y, Exact);
            before += letters[i];
        }
    }
}
