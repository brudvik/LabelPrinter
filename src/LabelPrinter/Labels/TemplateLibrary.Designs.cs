namespace LabelPrinter;

/// <summary>
/// The designed templates' layouts: elements placed by hand on a 40 × 30 mm label (stretched to the label
/// chosen; see <see cref="LabelTemplate.DocumentFor"/>), with rounded frames, lines and a motif where it
/// suits. A few shapes of design, each a function of the text and the motif: the motif beside the text,
/// above it, or a gift tag with lines to write on.
/// </summary>
public sealed partial class TemplateLibrary
{
    /// <summary>A label of the design size with these elements, placed by hand.</summary>
    private static LabelDocument Design(params LabelElement?[] elements) =>
        new() { AutoArrange = false, Elements = new ElementList(elements.OfType<LabelElement>()) };

    private static TextElement Text(string text, float x, float y, float w, float h, bool bold = true, int hAlign = 1) =>
        (TextElement)new TextElement { Text = Lines(text), Bold = bold, HAlign = hAlign }.Placed(new RectangleF(x, y, w, h), 0);

    /// <summary>A motif as a crisp picture in the box (kept in proportion), or null when there is none.</summary>
    private static PictureElement? Motif(string? key, float x, float y, float w, float h) =>
        Motifs.PictureData(key ?? "") is string data
            ? (PictureElement)new PictureElement { Picture = data, Dither = false }.Placed(new RectangleF(x, y, w, h), 0)
            : null;

    /// <summary>A rounded frame just inside the label's edge.</summary>
    private static ShapeElement Edge(float inset = 1, decimal stroke = 0.5m) =>
        (ShapeElement)new ShapeElement { Shape = ShapeKind.Rectangle, Rounded = true, StrokeMm = stroke }
            .Placed(new RectangleF(inset, inset, 40 - 2 * inset, 30 - 2 * inset), 0);

    private static ShapeElement Rule(float x, float y, float w, decimal stroke = 0.3m) =>
        (ShapeElement)new ShapeElement { Shape = ShapeKind.Line, StrokeMm = stroke }.Placed(new RectangleF(x, y - 0.5f, w, 1), 0);

    /// <summary>The motif on the left third, the text beside it, in a rounded frame.</summary>
    private static LabelDocument Beside(string text, string? motif) =>
        Design(Edge(), Motif(motif, 3, 4, 12, 22), Text(text, 16, 3.5f, 21, 23));

    /// <summary>The motif at the top, the text under it, a short line between, in a rounded frame.</summary>
    private static LabelDocument Above(string text, string? motif) =>
        Design(Edge(), Motif(motif, 14, 2.5f, 12, 10.5f), Rule(12, 14, 16), Text(text, 3, 15, 34, 12));

    /// <summary>A gift tag: the motif on the left, "To" and "From" with lines to write on, in a rounded frame.</summary>
    private static LabelDocument GiftTag(string? motif) =>
        Design(Edge(), Motif(motif, 3, 5, 11, 20),
            Text(Strings.TplTo, 15.5f, 5, 9, 6, bold: false, hAlign: 0), Rule(15.5f, 12.5f, 21),
            Text(Strings.TplFrom, 15.5f, 15.5f, 9, 6, bold: false, hAlign: 0), Rule(15.5f, 23, 21));

    /// <summary>A place card: a double frame, the name large in the middle and a line under it.</summary>
    private static LabelDocument PlaceCard(string text) =>
        Design(Edge(1, 0.6m), Edge(2.2f, 0.2m), Text(text, 4, 6, 32, 14), Rule(10, 23, 20));
}
