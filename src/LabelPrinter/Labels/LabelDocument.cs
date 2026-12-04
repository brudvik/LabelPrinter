using System.Text.Json;
using System.Text.Json.Serialization;

namespace LabelPrinter;

/// <summary>
/// Everything that describes one label: what is saved in a .label file and kept between runs.
/// Printer choice and offset belong to the PC, not to the label, so they are not in here.
/// A record, so two documents compare equal when every value is the same (used to spot unsaved changes).
/// </summary>
public sealed record LabelDocument
{
    public const string FileExtension = ".label";
    public const int CurrentFormatVersion = 1;

    /// <summary>"custom" for a custom size, otherwise a preset such as "40 × 30 mm".</summary>
    public const string CustomSize = "custom";

    public int FormatVersion { get; init; } = CurrentFormatVersion;
    public string LabelSize { get; init; } = "40 × 30 mm";
    public decimal WidthMm { get; init; } = 40;
    public decimal HeightMm { get; init; } = 30;

    /// <summary>The label text, lines separated by a plain newline (LF) whatever the platform.</summary>
    public string Text { get; init; } = "";

    /// <summary>Font family name. If it is not installed when the file is opened, Arial is used instead.</summary>
    public string FontFamily { get; init; } = "Arial";

    /// <summary>Font size in points; used only when <see cref="AutoFit"/> is off.</summary>
    public decimal FontSizePt { get; init; } = 14;

    /// <summary>Make the text as large as fits on the label.</summary>
    public bool AutoFit { get; init; } = true;

    public bool Bold { get; init; } = true;

    /// <summary>0 = left, 1 = centre, 2 = right.</summary>
    public int HAlign { get; init; } = 1;

    /// <summary>0 = top, 1 = middle, 2 = bottom.</summary>
    public int VAlign { get; init; } = 1;

    /// <summary>White margin inside the label edge, in mm.</summary>
    public decimal PaddingMm { get; init; } = 1.5m;

    /// <summary>A thin line around the label.</summary>
    public bool Border { get; init; }

    /// <summary>Text and code turned a quarter, running along the label.</summary>
    public bool Rotate90 { get; init; }

    /// <summary>White on black.</summary>
    public bool Invert { get; init; }

    /// <summary>A QR code or barcode on the label. Stored by name ("QrCode"), so the file stays readable.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<CodeType>))]
    public CodeType CodeType { get; init; } = CodeType.None;

    /// <summary>What the code holds. Kept when the type is None, so switching back restores it.</summary>
    public string CodeData { get; init; } = "";

    /// <summary>
    /// The number the next printed label gets for {counter}. Moves on after each print, so numbering carries on
    /// where it left off, also after the file is closed and opened again.
    /// </summary>
    public int CounterNext { get; init; } = 1;

    /// <summary>
    /// The CSV list printed from, one label per row; null for none. Stored as a full path; if the file is not
    /// there when the label is opened, one with the same name next to the .label file is used, so a label
    /// and its list can be moved or shared together.
    /// </summary>
    public string? DataFile { get; init; }

    /// <summary>
    /// A logo or photo on the label, as a PNG in base64; null for none. Stored in the file itself, so a label
    /// can be moved or shared without losing it. Shrunk on import (see <see cref="ImageDithering.ForLabel"/>), so
    /// files stay small.
    /// </summary>
    public string? Picture { get; init; }

    /// <summary>Picture as dot patterns (photos) rather than a plain threshold (logos).</summary>
    public bool PictureDither { get; init; } = true;

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keep æøå readable
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    /// <summary>
    /// Where a label's list file is: as stored, or, if that is gone, a file of the same name next to the
    /// .label file at <paramref name="labelPath"/> (for a label and list moved or shared together).
    /// Returns the stored path when neither exists, so the window can say which file is missing.
    /// </summary>
    public static string? ResolveDataFile(string? stored, string? labelPath)
    {
        if (stored is null || File.Exists(stored) || labelPath is null) return stored;
        string beside = Path.Combine(Path.GetDirectoryName(labelPath) ?? "", Path.GetFileName(stored));
        return File.Exists(beside) ? beside : stored;
    }

    /// <summary>Reads a label file.</summary>
    /// <exception cref="InvalidDataException">The file is not a label file.</exception>
    public static LabelDocument Load(string path)
    {
        try
        {
            var doc = JsonSerializer.Deserialize<LabelDocument>(File.ReadAllText(path), Json)
                ?? throw new InvalidDataException(Strings.InvalidLabelFile);
            return doc with { Text = NormalizeText(doc.Text) };
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(Strings.InvalidLabelFile, ex);
        }
    }

    /// <summary>Writes the label file, via a temporary file so a failed save never leaves half a file.</summary>
    public void Save(string path)
    {
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this with { FormatVersion = CurrentFormatVersion }, Json));
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>
    /// What the label shows, with the variables filled in for <paramref name="now"/> and the first counter
    /// number, for drawing it without the window (as the template picker does). A list's columns stay as
    /// typed ({name}), since no list is open. The caller disposes the picture, if there is one.
    /// </summary>
    public LabelContent ToContent(DateTime now) => new(
        Text: LabelVariables.Expand(NormalizeText(Text), now, CounterNext),
        FontFamily: FontFamily,
        Bold: Bold,
        FontSizePt: (float)FontSizePt,
        AutoFit: AutoFit,
        HAlign: (StringAlignment)Math.Clamp(HAlign, 0, 2),
        VAlign: (StringAlignment)Math.Clamp(VAlign, 0, 2),
        PaddingMm: (float)PaddingMm,
        Border: Border,
        Invert: Invert,
        Rotate90: Rotate90,
        CodeType: CodeType,
        CodeData: LabelVariables.Expand(CodeData, now, CounterNext),
        Picture: DecodePicture(Picture),
        Dither: PictureDither);

    /// <summary>The stored picture as an image, or null if there is none or it cannot be read.</summary>
    public static Bitmap? DecodePicture(string? base64)
    {
        if (base64 is null) return null;
        try
        {
            // Image.FromStream needs its stream for the image's lifetime; a Bitmap copy does not.
            using var stream = new MemoryStream(Convert.FromBase64String(base64));
            using var decoded = Image.FromStream(stream);
            return new Bitmap(decoded);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return null;
        }
    }

    public static string NormalizeText(string? text) => (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');

    /// <summary>The text with Windows line breaks, as a TextBox wants it.</summary>
    public static string ForTextBox(string? text) => NormalizeText(text).Replace("\n", "\r\n");
}
