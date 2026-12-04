using System.Text.Json;
using System.Text.Json.Serialization;

namespace LabelPrinter;

/// <summary>
/// Everything that describes one label: what is saved in a .label file and kept between runs.
/// Printer choice and offset belong to the PC, not to the label, so they are not in here.
/// A record, so two documents compare equal when every value is the same (used to spot unsaved changes).
/// <para>
/// Format 2 (this one) keeps what is on the label as <see cref="Elements"/>; format 1 had one text, one code
/// and one picture as plain fields, and is read into elements (see LabelDocument.Legacy.cs).
/// </para>
/// </summary>
public sealed partial record LabelDocument
{
    public const string FileExtension = ".label";
    public const int CurrentFormatVersion = 2;

    /// <summary>"custom" for a custom size, otherwise a preset such as "40 × 30 mm".</summary>
    public const string CustomSize = "custom";

    /// <summary>The format the file was written in; a label in memory is always the current format.</summary>
    public int FormatVersion { get => _formatVersion; init => _formatVersion = value; }
    private int _formatVersion = CurrentFormatVersion;
    public string LabelSize { get; init; } = "40 × 30 mm";
    public decimal WidthMm { get; init; } = 40;
    public decimal HeightMm { get; init; } = 30;

    /// <summary>White margin inside the label edge, in mm: kept free by the automatic layout.</summary>
    public decimal PaddingMm { get; init; } = 1.5m;

    /// <summary>A thin line around the label.</summary>
    public bool Border { get; init; }

    /// <summary>White on black.</summary>
    public bool Invert { get; init; }

    /// <summary>
    /// The app places the text, code and picture itself (as it always has), until the user moves or sizes
    /// something on the label; then every element keeps the place it was given.
    /// </summary>
    public bool AutoArrange { get; init; } = true;

    /// <summary>With <see cref="AutoArrange"/>: the layout runs along the label, everything turned a quarter.</summary>
    public bool Rotate90 { get; init; }

    /// <summary>What is on the label, in drawing order. A new label has one empty text.</summary>
    public ElementList Elements { get => _elements; init => _elements = value; }
    private ElementList _elements = new([new TextElement()]); // a field, so a label from an older file can be filled in after reading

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

    /// <summary>The list rows to print, as written ("1-5, 8"); null or blank for every row.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DataRows { get; init; }

    /// <summary>The list column that says how many of each row to print; null: the copies field, the same for all.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CopiesColumn { get; init; }

    /// <summary>Cells of the list changed in the app, laid over the file when it is read; null for none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DataEdits? DataEdits { get; init; }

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
            return JsonSerializer.Deserialize<LabelDocument>(File.ReadAllText(path), Json)
                ?? throw new InvalidDataException(Strings.InvalidLabelFile);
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

    /// <summary>A picture stored in a label (base64 PNG) as a new image, or null if it cannot be read. The caller owns it.</summary>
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
