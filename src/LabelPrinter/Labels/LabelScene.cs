namespace LabelPrinter;

/// <summary>
/// A label ready to draw: its size, whether it is inverted or has a border, and the things on it, each in
/// its own box. This is what <see cref="LabelRenderer"/> draws; the saved label (with variables such as
/// {date} not yet filled in) is turned into one for every label printed.
/// </summary>
/// <param name="Items">Drawn in this order, so a later item lies on top of an earlier one.</param>
public sealed record LabelScene(float WidthMm, float HeightMm, bool Invert, bool Border, IReadOnlyList<SceneItem> Items);

/// <summary>
/// One thing on a label. <paramref name="BoundsMm"/> is its box before turning, in millimetres from the
/// label's top left corner; <paramref name="Rotation"/> turns it clockwise, in degrees, about the box's centre.
/// </summary>
public abstract record SceneItem(RectangleF BoundsMm, float Rotation);

/// <summary>
/// Text in its box: as large as fits (<paramref name="AutoFit"/>) or at a fixed size, aligned in the box;
/// <paramref name="LineSpacing"/> is a share of the font's line height, <paramref name="LetterSpacing"/> per cent of its size.
/// </summary>
public sealed record SceneText(RectangleF BoundsMm, float Rotation, string Text, string FontFamily, bool Bold,
    float FontSizePt, bool AutoFit, StringAlignment HAlign, StringAlignment VAlign,
    bool Italic = false, bool Underline = false, float LineSpacing = 1, float LetterSpacing = 0, bool Inverted = false)
    : SceneItem(BoundsMm, Rotation)
{
    /// <summary>A text element as drawn, its text given (variables filled in, or as typed).</summary>
    public static SceneText Of(TextElement t, string text, float rotation) =>
        new(t.Bounds, rotation, text, t.FontFamily, t.Bold, (float)t.FontSizePt, t.AutoFit,
            (StringAlignment)Math.Clamp(t.HAlign, 0, 2), (StringAlignment)Math.Clamp(t.VAlign, 0, 2),
            t.Italic, t.Underline, (float)t.LineSpacing, (float)t.LetterSpacing, t.Inverted);
}

/// <summary>
/// A QR code or barcode, as large as its box allows on whole printer dots (so it scans), centred in it; a
/// barcode has its digits under the bars. Turned only by whole quarters: at other angles the dots would
/// blur and the code might not scan.
/// </summary>
public sealed record SceneCode(RectangleF BoundsMm, float Rotation, CodeType CodeType, string Data) : SceneItem(BoundsMm, Rotation);

/// <summary>A picture, as large as its box allows with its proportions kept, centred in it. The caller keeps the image.</summary>
/// <param name="Dither">Dot patterns for shading (photos), or a plain threshold for crisp edges (logos, motifs).</param>
/// <param name="Brightness">−100 (darker) … 100 (lighter); see <see cref="ImageDithering.BrightnessCurve"/>.</param>
public sealed record ScenePicture(RectangleF BoundsMm, float Rotation, Image Picture, bool Dither, float Brightness = 0) : SceneItem(BoundsMm, Rotation);

/// <summary>
/// A line (across the middle of the box, as long as the box is wide), a frame along the box's edge or an
/// ellipse in it, <paramref name="StrokeMm"/> thick or <paramref name="Filled"/>; a frame may have
/// <paramref name="Rounded"/> corners, any outline a <paramref name="Dash"/>, a line arrowheads.
/// </summary>
public sealed record SceneShape(RectangleF BoundsMm, float Rotation, ShapeKind Shape, float StrokeMm, bool Filled, bool Rounded = false,
    LineDash Dash = LineDash.Solid, bool StartArrow = false, bool EndArrow = false, FillPattern Pattern = FillPattern.Solid)
    : SceneItem(BoundsMm, Rotation);
