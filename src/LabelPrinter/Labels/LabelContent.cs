namespace LabelPrinter;

/// <summary>What to put on a label.</summary>
/// <param name="Text">The label text; may have several lines.</param>
/// <param name="FontSizePt">Ignored when <paramref name="AutoFit"/> is true.</param>
/// <param name="AutoFit">Use the largest font size at which the text fits.</param>
/// <param name="PaddingMm">White margin inside the label edge; also counts towards a code's quiet zone.</param>
/// <param name="Invert">White on black. Codes are inverted too; most phones read an inverted QR code,
/// but many barcode scanners do not read inverted barcodes.</param>
/// <param name="Rotate90">Lay everything out across the label's length, turned a quarter.</param>
/// <param name="CodeType">A QR code or barcode to add, or <see cref="CodeType.None"/>.</param>
/// <param name="CodeData">What the code holds, e.g. a web address or a product number.</param>
/// <param name="Picture">A logo or photo to add, or null. Shown in black and white; the caller keeps it.</param>
/// <param name="Dither">How the picture becomes black and white: dot patterns for shading (photos),
/// or a plain threshold for crisp edges (logos); see <see cref="ImageDithering"/>.</param>
/// <param name="LineSpacing">How far apart the text's lines are, as a share of the font's line height.</param>
/// <param name="LetterSpacing">Extra room after each letter, in per cent of the font size.</param>
public sealed record LabelContent(
    string Text,
    string FontFamily,
    bool Bold,
    float FontSizePt,
    bool AutoFit,
    StringAlignment HAlign,
    StringAlignment VAlign,
    float PaddingMm,
    bool Border,
    bool Invert,
    bool Rotate90,
    CodeType CodeType = CodeType.None,
    string? CodeData = null,
    Image? Picture = null,
    bool Dither = true,
    bool Italic = false,
    bool Underline = false,
    float LineSpacing = 1,
    float LetterSpacing = 0,
    float PictureBrightness = 0,
    bool TextInverted = false);
