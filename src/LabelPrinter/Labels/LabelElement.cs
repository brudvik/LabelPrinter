using System.Text.Json;
using System.Text.Json.Serialization;

namespace LabelPrinter;

/// <summary>
/// One thing on a label: a text, a code, a picture or a shape, in a box in millimetres from the label's top left
/// corner, turned clockwise about the box's centre. Saved in the .label file by kind ("Kind": "Text").
/// Variables such as {date} stay as typed; they are filled in when the label is drawn.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "Kind")]
[JsonDerivedType(typeof(TextElement), "Text")]
[JsonDerivedType(typeof(CodeElement), "Code")]
[JsonDerivedType(typeof(PictureElement), "Picture")]
[JsonDerivedType(typeof(ShapeElement), "Shape")]
public abstract record LabelElement
{
    public decimal X { get; init; }
    public decimal Y { get; init; }
    public decimal Width { get; init; }
    public decimal Height { get; init; }

    /// <summary>Degrees clockwise. A code turns only by whole quarters when drawn, so it scans.</summary>
    public decimal Rotation { get; init; }

    /// <summary>
    /// Switched off in the layers list: kept in the file but neither shown nor printed. Left out of the
    /// file while false, so labels without hidden layers read as before.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Hidden { get; init; }

    /// <summary>
    /// Locked in place: a click on the label goes through it and a selection rectangle passes it by, so a
    /// background or frame is not moved by mistake. It is still chosen, shown and changed in the layers list.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Locked { get; init; }

    /// <summary>
    /// The group the element belongs to (0: none): elements with the same number are chosen, moved and
    /// sized together, and lie together in the order (see <see cref="LayerOrder"/>). Left out while 0.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Group { get; init; }

    /// <summary>The box as the renderer takes it.</summary>
    [JsonIgnore]
    public RectangleF Bounds => new((float)X, (float)Y, (float)Width, (float)Height);

    /// <summary>The same element in another box (millimetres, rounded to a hundredth of a dot's worth).</summary>
    public LabelElement Placed(RectangleF bounds, float rotation) => this with
    {
        X = Round(bounds.X), Y = Round(bounds.Y), Width = Round(bounds.Width), Height = Round(bounds.Height),
        Rotation = Round(rotation),
    };

    // Four decimals: far finer than a printer dot (0.125 mm), and a box made from whole dots reads back to the same dots.
    private static decimal Round(float value) => Math.Round((decimal)value, 4);
}

/// <summary>Text in its box, as large as fits or at a fixed size, aligned in the box.</summary>
public sealed record TextElement : LabelElement
{
    /// <summary>Lines separated by a plain newline (LF) whatever the platform.</summary>
    public string Text { get; init; } = "";

    /// <summary>If it is not installed when the file is opened, Arial is used instead.</summary>
    public string FontFamily { get; init; } = "Arial";

    /// <summary>Used only when <see cref="AutoFit"/> is off.</summary>
    public decimal FontSizePt { get; init; } = 14;

    /// <summary>As large as fits in the box.</summary>
    public bool AutoFit { get; init; } = true;

    public bool Bold { get; init; } = true;

    /// <summary>Slanted letters; saved only when set.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Italic { get; init; }

    /// <summary>A line under each line of text; saved only when set.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Underline { get; init; }

    /// <summary>How far apart the lines are, as a share of the font's own line height: 1 is as the font has it.</summary>
    public decimal LineSpacing { get; init; } = 1;

    /// <summary>Extra room after each letter, in per cent of the font size (negative draws them closer); 0 is as the font has it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public decimal LetterSpacing { get; init; }

    /// <summary>
    /// White text on a black box filling the element (a heading bar, a warning); on an inverted label the
    /// other way round. Saved only when set.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Inverted { get; init; }

    /// <summary>0 = left, 1 = centre, 2 = right.</summary>
    public int HAlign { get; init; } = 1;

    /// <summary>0 = top, 1 = middle, 2 = bottom.</summary>
    public int VAlign { get; init; } = 1;
}

/// <summary>A QR code or barcode, as large as its box allows on whole printer dots.</summary>
public sealed record CodeElement : LabelElement
{
    /// <summary>Stored by name ("QrCode"), so the file stays readable.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<CodeType>))]
    public CodeType CodeType { get; init; } = CodeType.QrCode;

    /// <summary>What the code holds, e.g. a web address or a product number.</summary>
    public string Data { get; init; } = "";
}

/// <summary>
/// A logo, motif or photo, kept in the file itself as a PNG in base64, so a label can be moved or shared
/// without losing it. Shrunk on import (see <see cref="ImageDithering.ForLabel"/>), so files stay small.
/// </summary>
public sealed record PictureElement : LabelElement
{
    public string Picture { get; init; } = "";

    /// <summary>Dot patterns for shading (photos) rather than a plain threshold (logos, motifs).</summary>
    public bool Dither { get; init; } = true;

    /// <summary>−100 (darker) … 100 (lighter): lifts or lowers the greys, white and black kept; 0 as it is.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Brightness { get; init; }
}

/// <summary>The kinds of shape: a line across the middle of the box, a frame along its edge, or an ellipse in it.</summary>
public enum ShapeKind
{
    Line,
    Rectangle,
    Ellipse,
    /// <summary>Pointing up, its base along the bottom of the box.</summary>
    Triangle,
    /// <summary>A rhombus touching the middle of each side of the box.</summary>
    Diamond,
    /// <summary>Five points, the top one up.</summary>
    Star,
    /// <summary>A block arrow pointing right (turn it to point elsewhere).</summary>
    Arrow,
}

/// <summary>How a filled shape is filled: whole, or with a pattern that prints lighter (stripes, a grid, dots, grey).</summary>
public enum FillPattern
{
    Solid,
    Stripes,
    Grid,
    Dots,
    Grey,
}

/// <summary>How a line or an outline is drawn: whole, in dashes, or in dots.</summary>
public enum LineDash
{
    Solid,
    Dashed,
    Dotted,
}

/// <summary>A line, frame or ellipse drawn in its box, as an outline of a given thickness or filled.</summary>
public sealed record ShapeElement : LabelElement
{
    /// <summary>Stored by name ("Line"), so the file stays readable.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<ShapeKind>))]
    public ShapeKind Shape { get; init; } = ShapeKind.Line;

    /// <summary>How thick the line or outline is. Never drawn thinner than one printer dot.</summary>
    public decimal StrokeMm { get; init; } = 0.5m;

    /// <summary>A frame or ellipse filled black instead of drawn as an outline (a line ignores it).</summary>
    public bool Filled { get; init; }

    /// <summary>What a filled shape is filled with: whole, or a pattern. Stored by name; saved only when not whole.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [JsonConverter(typeof(JsonStringEnumConverter<FillPattern>))]
    public FillPattern Pattern { get; init; }

    /// <summary>A frame with rounded corners (only a frame has corners to round).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Rounded { get; init; }

    /// <summary>The line or outline whole, dashed or dotted. Stored by name ("Dashed").</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [JsonConverter(typeof(JsonStringEnumConverter<LineDash>))]
    public LineDash Dash { get; init; }

    /// <summary>An arrowhead at the line's start (its left end, unturned); only a line has ends.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool StartArrow { get; init; }

    /// <summary>An arrowhead at the line's end (its right end, unturned).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool EndArrow { get; init; }
}

/// <summary>
/// A label's elements in order (later ones on top). Two lists are equal when their elements are, so two
/// labels compare equal when everything on them is the same (used to spot unsaved changes and for undo).
/// </summary>
[JsonConverter(typeof(ElementListConverter))]
public sealed class ElementList(IEnumerable<LabelElement> elements) : IReadOnlyList<LabelElement>, IEquatable<ElementList>
{
    private readonly LabelElement[] _items = [.. elements];

    public static ElementList Empty { get; } = new([]);

    public int Count => _items.Length;
    public LabelElement this[int index] => _items[index];
    public IEnumerator<LabelElement> GetEnumerator() => ((IEnumerable<LabelElement>)_items).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _items.GetEnumerator();

    public bool Equals(ElementList? other) => other is not null && _items.AsSpan().SequenceEqual(other._items);
    public override bool Equals(object? obj) => Equals(obj as ElementList);
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var item in _items) hash.Add(item);
        return hash.ToHashCode();
    }

    public static implicit operator ElementList(LabelElement[] elements) => new(elements);
    public static implicit operator ElementList(List<LabelElement> elements) => new(elements);

    /// <summary>Written and read as a plain JSON array of elements, each with its "Kind".</summary>
    private sealed class ElementListConverter : JsonConverter<ElementList>
    {
        public override ElementList Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new(JsonSerializer.Deserialize<LabelElement[]>(ref reader, options) ?? []);

        public override void Write(Utf8JsonWriter writer, ElementList value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, value._items, options);
    }
}
