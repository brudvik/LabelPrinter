namespace LabelPrinter;

/// <summary>
/// Where a code and the text go on a label, in printer dots (203 dpi) on the unrotated canvas.
/// </summary>
/// <param name="Code">The code itself, without its quiet zone.</param>
/// <param name="Module">Size of one module in printer dots: always a whole number, so every bar and
/// square has the same width and the code scans.</param>
/// <param name="Text">What is left for the label text.</param>
/// <param name="Caption">Under a barcode: where its digits or text are printed. Empty for a QR code.</param>
internal readonly record struct CodeLayout(Rectangle Code, int Module, Rectangle Text, Rectangle Caption);

/// <summary>
/// The app's own layout of a label with one text, one code and one picture: where each goes so that they
/// share the label well. Used for labels nobody has arranged by hand (a new label, a template, a label
/// saved before items could be moved), and gives the items their first places when the user starts moving them.
/// </summary>
public static class AutoLayout
{
    /// <summary>
    /// The label as the app has always laid it out, as items in boxes: the code first (a QR code on the left,
    /// a barcode along the bottom), then the picture in what is left (on the left of the text), and the text
    /// in the rest. With <see cref="LabelContent.Rotate90"/> the same layout runs along the label, every item
    /// turned a quarter. Boxes lie on whole printer dots, so codes and pictures draw exactly as before.
    /// </summary>
    /// <param name="codeProblem">Why the code is not on the label (invalid, or too large), or null.</param>
    public static LabelScene Arrange(LabelContent c, float widthMm, float heightMm, out string? codeProblem)
    {
        int Dots(float mm) => LabelRenderer.MmToDots(mm);
        // Laid out on a canvas turned with the label: width and height swapped when the label is turned.
        int cw = c.Rotate90 ? Dots(heightMm) : Dots(widthMm);
        int ch = c.Rotate90 ? Dots(widthMm) : Dots(heightMm);
        int pad = Dots(c.PaddingMm);
        bool hasText = !string.IsNullOrWhiteSpace(c.Text);
        var area = Rectangle.FromLTRB(pad, pad, cw - pad, ch - pad);
        var items = new List<SceneItem>();

        var (matrix, problem) = BarcodeEncoder.Encode(c.CodeType, c.CodeData);
        if (matrix is not null)
        {
            // A border is a black line near the edge: only the white inside it counts as quiet zone.
            int quietCredit = c.Border ? Math.Max(0, pad - Dots(LabelRenderer.BorderInsetMm + LabelRenderer.BorderWidthMm)) : pad;
            if (LayoutCode(matrix, c.CodeType, new Size(cw, ch), pad, hasText, quietCredit) is CodeLayout l)
            {
                var box = matrix.IsLinear ? Rectangle.FromLTRB(l.Code.Left, l.Code.Top, l.Code.Right, l.Caption.Bottom) : l.Code;
                var (bounds, rotation) = OnLabel(box, ch, c.Rotate90);
                items.Add(new SceneCode(bounds, rotation, c.CodeType, c.CodeData ?? ""));
                area = l.Text;
            }
            else
            {
                problem = Strings.CodeDoesNotFit;
            }
        }
        codeProblem = problem;

        if (c.Picture is not null && area.Width > 4 && area.Height > 4)
        {
            var (picture, text) = LayoutPicture(c.Picture.Size, area, hasText);
            if (!picture.IsEmpty)
            {
                var (bounds, rotation) = OnLabel(picture, ch, c.Rotate90);
                items.Add(new ScenePicture(bounds, rotation, c.Picture, c.Dither, c.PictureBrightness));
                area = text;
            }
        }

        if (!string.IsNullOrEmpty(c.Text) && area.Width > 4 && area.Height > 4)
        {
            var (bounds, rotation) = OnLabel(area, ch, c.Rotate90);
            items.Add(new SceneText(bounds, rotation, c.Text, c.FontFamily, c.Bold, c.FontSizePt, c.AutoFit, c.HAlign, c.VAlign,
                c.Italic, c.Underline, c.LineSpacing, c.LetterSpacing, c.TextInverted));
        }
        return new LabelScene(widthMm, heightMm, c.Invert, c.Border, items);
    }

    /// <summary>
    /// A box on the layout canvas (printer dots) as a box on the label in millimetres. On a turned label the
    /// canvas is turned a quarter clockwise: a box centred at (x, y) ends up centred at (canvas height − y, x),
    /// turned 90°, which maps every dot onto a dot.
    /// </summary>
    private static (RectangleF Bounds, float Rotation) OnLabel(Rectangle box, int canvasHeight, bool turned)
    {
        const float mmPerDot = 25.4f / LabelRenderer.Dpi;
        if (!turned) return (new RectangleF(box.X * mmPerDot, box.Y * mmPerDot, box.Width * mmPerDot, box.Height * mmPerDot), 0);
        float cx = canvasHeight - (box.Y + box.Height / 2f), cy = box.X + box.Width / 2f;
        return (new RectangleF((cx - box.Width / 2f) * mmPerDot, (cy - box.Height / 2f) * mmPerDot,
            box.Width * mmPerDot, box.Height * mmPerDot), 90);
    }

    /// <summary>
    /// Places a code on the canvas (all in printer dots), choosing the largest whole-dot module that fits.
    /// <list type="bullet">
    /// <item>A QR code goes on the left, as tall as the label allows (at most 60 % of the width when there
    /// is text), with the text to its right. Alone, it is centred.</item>
    /// <item>A barcode goes along the bottom, centred, with its digits under it and the text above.
    /// Alone, it takes the whole height.</item>
    /// </list>
    /// The quiet zone is kept on every side; at the edges, <paramref name="quietCredit"/> dots of the label's
    /// margin count towards it (all of it, unless a border line runs through it).
    /// Returns null if the code would need modules smaller than <see cref="LabelRenderer.MinModuleDots"/>.
    /// </summary>
    internal static CodeLayout? LayoutCode(BarcodeMatrix m, CodeType type, Size canvas, int pad, bool hasText,
        int? quietCredit = null)
    {
        int credit = Math.Min(pad, quietCredit ?? pad);
        int quietModules = BarcodeEncoder.QuietZoneModules(type);
        int availW = canvas.Width - 2 * pad;
        int availH = canvas.Height - 2 * pad;

        if (!m.IsLinear)
        {
            int maxSide = Math.Min(availH, hasText ? availW * 6 / 10 : availW);
            for (int module = maxSide / m.Width; module >= LabelRenderer.MinModuleDots; module--)
            {
                int side = m.Width * module;
                int quiet = quietModules * module;
                int edge = Math.Max(0, quiet - credit);     // quiet zone beyond the label margin
                int width = hasText ? edge + side + quiet : edge + side + edge;
                if (side + 2 * edge > availH || width > availW) continue;

                int x = hasText ? pad + edge : (canvas.Width - side) / 2;
                var code = new Rectangle(x, (canvas.Height - side) / 2, side, side);
                var text = hasText
                    ? Rectangle.FromLTRB(code.Right + quiet, pad, canvas.Width - pad, canvas.Height - pad)
                    : Rectangle.Empty;
                return new CodeLayout(code, module, text, Rectangle.Empty);
            }
            return null;
        }

        int captionH = LabelRenderer.MmToDots(2.8f);   // digits under the bars
        int captionGap = LabelRenderer.MmToDots(0.4f);
        int textGap = LabelRenderer.MmToDots(1f);      // between the label text and the bars
        for (int module = availW / m.Width; module >= LabelRenderer.MinModuleDots; module--)
        {
            int width = m.Width * module;
            int edge = Math.Max(0, quietModules * module - credit);
            if (width + 2 * edge > availW) continue;

            int barsSpace = availH - captionH - captionGap;
            int barsH = hasText ? Math.Max(LabelRenderer.MmToDots(6f), barsSpace * 45 / 100) : barsSpace;
            if (barsH < LabelRenderer.MmToDots(4f) || barsH > barsSpace) return null; // label too low for readable bars

            int top = canvas.Height - pad - captionH - captionGap - barsH;
            var code = new Rectangle((canvas.Width - width) / 2, top, width, barsH);
            var caption = new Rectangle(code.X, code.Bottom + captionGap, width, captionH);
            var text = hasText ? Rectangle.FromLTRB(pad, pad, canvas.Width - pad, top - textGap) : Rectangle.Empty;
            return new CodeLayout(code, module, text, caption);
        }
        return null;
    }

    /// <summary>
    /// Places a picture in <paramref name="area"/> (printer dots), as large as its proportions allow.
    /// With text it goes on the left, at most 45 % of the width, centred top to bottom, and the text gets
    /// what is right of it; alone it is centred. Returns an empty picture rectangle if there is no room.
    /// </summary>
    internal static (Rectangle Picture, Rectangle Text) LayoutPicture(Size picture, Rectangle area, bool hasText)
    {
        int gap = LabelRenderer.MmToDots(1f);
        var max = hasText ? new Size(area.Width * 45 / 100, area.Height) : area.Size;
        if (max.Width < 4 || max.Height < 4) return (Rectangle.Empty, area);

        var size = ImageDithering.FitSize(picture, max);
        int x = hasText ? area.X : area.X + (area.Width - size.Width) / 2;
        var placed = new Rectangle(x, area.Y + (area.Height - size.Height) / 2, size.Width, size.Height);
        var text = hasText ? Rectangle.FromLTRB(placed.Right + gap, area.Top, area.Right, area.Bottom) : Rectangle.Empty;
        return (placed, text);
    }
}
