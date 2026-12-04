using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace LabelPrinter;

/// <summary>
/// Toolbar and menu icons, drawn at run time so they stay sharp at any display scaling:
/// most come from Windows' own icon font (Segoe Fluent Icons on Windows 11, Segoe MDL2 Assets on 10),
/// a few that the font lacks are drawn by hand.
/// </summary>
public sealed class Icons
{
    // Code points in Segoe Fluent Icons / Segoe MDL2 Assets.
    public const char Print = '\uE749';
    public const char Bold = '\uE8DD';
    public const char FontGlyph = '\uE8D2';
    public const char FitToBox = '\uE740';
    public const char Rotate = '\uE7AD';
    public const char Square = '\uE739';
    public const char AlignLeft = '\uE8E4';
    public const char AlignCenter = '\uE8E3';
    public const char AlignRight = '\uE8E2';
    public const char Grid = '\uE80A';
    public const char Refresh = '\uE72C';
    public const char Info = '\uE946';
    public const char Exit = '\uE7E8';
    public const char Open = '\uE8E5';
    public const char Save = '\uE74E';
    public const char History = '\uE81C';
    public const char NewDoc = '\uE8A5';

    // Written as numbers rather than escapes; same font as above.
    public const char ChevronLeft = (char)0xE76B;
    public const char ChevronRight = (char)0xE76C;
    public const char Clear = (char)0xE711;
    public const char Bluetooth = (char)0xE702;
    public const char Undo = (char)0xE7A7;
    public const char Redo = (char)0xE7A6;
    public const char Preview = (char)0xE890; // "View": an eye

    private readonly int _size;
    private readonly string _family;
    private readonly Color _ink = SystemColors.ControlText;

    /// <param name="size">Icon size in pixels (16 at 100 % scaling).</param>
    public Icons(int size)
    {
        _size = size;
        using var fonts = new InstalledFontCollection();
        _family = fonts.Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
    }

    public Bitmap Glyph(char glyph, Color? color = null)
    {
        var bmp = new Bitmap(_size, _size);
        using var g = Graphics.FromImage(bmp);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var font = new Font(_family, _size * 0.75f, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color ?? _ink);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(glyph.ToString(), font, brush, new RectangleF(0, 0, _size, _size), fmt);
        return bmp;
    }

    /// <summary>A box with a bar at the top (0), middle (1) or bottom (2): vertical alignment.</summary>
    public Bitmap VerticalAlign(int where)
    {
        return Draw(g =>
        {
            float s = _size, m = s * 0.12f, line = Math.Max(1f, s / 16f);
            using var pen = new Pen(_ink, line);
            g.DrawRectangle(pen, m, m, s - 2 * m - line, s - 2 * m - line);
            float barH = s * 0.16f, barW = s * 0.5f;
            float y = where switch { 0 => m + s * 0.12f, 1 => (s - barH) / 2f, _ => s - m - s * 0.12f - barH - line };
            using var brush = new SolidBrush(_ink);
            g.FillRectangle(brush, (s - barW) / 2f, y, barW, barH);
        });
    }

    /// <summary>A circle, half filled: white on black.</summary>
    public Bitmap Invert()
    {
        return Draw(g =>
        {
            float s = _size, m = s * 0.14f, line = Math.Max(1f, s / 16f);
            var r = new RectangleF(m, m, s - 2 * m, s - 2 * m);
            using var brush = new SolidBrush(_ink);
            g.FillPie(brush, r.X, r.Y, r.Width, r.Height, 90, 180);
            using var pen = new Pen(_ink, line);
            g.DrawEllipse(pen, r);
        });
    }

    /// <summary>A ruler with tick marks: calibration.</summary>
    public Bitmap Ruler()
    {
        return Draw(g =>
        {
            float s = _size, line = Math.Max(1f, s / 16f);
            var body = new RectangleF(s * 0.06f, s * 0.3f, s * 0.88f - line, s * 0.4f);
            using var pen = new Pen(_ink, line);
            g.DrawRectangle(pen, body.X, body.Y, body.Width, body.Height);
            for (int i = 1; i <= 5; i++)
            {
                float x = body.X + body.Width * i / 6f;
                float len = i % 2 == 1 ? body.Height * 0.5f : body.Height * 0.3f;
                g.DrawLine(pen, x, body.Y, x, body.Y + len);
            }
        });
    }

    /// <summary>A small filled circle in the given colour, for the printer status.</summary>
    public Bitmap Dot(Color color)
    {
        return Draw(g =>
        {
            float s = _size, d = s * 0.55f;
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, (s - d) / 2f, (s - d) / 2f, d, d);
        });
    }

    private Bitmap Draw(Action<Graphics> paint)
    {
        var bmp = new Bitmap(_size, _size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        paint(g);
        return bmp;
    }
}
