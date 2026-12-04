using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace LabelPrinter;

/// <summary>
/// The part of the document about what is on the label: the main text, code and picture (the ones the
/// window's cards edit), placing them as the app always has while <see cref="AutoArrange"/> is on, and
/// turning the label into a <see cref="LabelScene"/> to draw, with variables filled in.
/// </summary>
public sealed partial record LabelDocument
{
    /// <summary>The first text on the label: the one the text card and the font toolbar edit.</summary>
    [JsonIgnore] public TextElement? MainText => Elements.OfType<TextElement>().FirstOrDefault();

    /// <summary>The first code on the label: the one the code card edits.</summary>
    [JsonIgnore] public CodeElement? MainCode => Elements.OfType<CodeElement>().FirstOrDefault();

    /// <summary>The first picture on the label: the one the picture card edits.</summary>
    [JsonIgnore] public PictureElement? MainPicture => Elements.OfType<PictureElement>().FirstOrDefault();

    /// <summary>The <paramref name="n"/>-th element of a kind (0 = the first), or null if there are fewer.</summary>
    public T? Nth<T>(int n) where T : LabelElement => n < 0 ? null : Elements.OfType<T>().ElementAtOrDefault(n);

    /// <summary>
    /// The label with its main text, code and picture replaced (null takes one away, a new one is added:
    /// a code or picture under the texts, a text on top), then placed again if the app arranges the label.
    /// The elements passed keep their boxes; a new one on a label arranged by hand gets the box the app
    /// would give it.
    /// </summary>
    public LabelDocument WithMain(TextElement? text, CodeElement? code, PictureElement? picture) =>
        WithEdited(text, code, picture, default);

    /// <summary>
    /// As <see cref="WithMain"/>, for the text, code and picture the window edits (<paramref name="at"/>
    /// says which of each kind): the others are kept as they are.
    /// </summary>
    public LabelDocument WithEdited(TextElement? text, CodeElement? code, PictureElement? picture, EditTargets at)
    {
        var list = Elements.ToList();
        var placedByApp = AutoArrange ? null : (this with { AutoArrange = true, Elements = ElementList.Empty }).WithMain(text, code, picture);
        Replace(list, text, at.Text, atEnd: true, placedByApp?.MainText);
        Replace(list, code, at.Code, atEnd: false, placedByApp?.MainCode);
        Replace(list, picture, at.Picture, atEnd: false, placedByApp?.MainPicture);
        return (this with { Elements = list }).Arranged();
    }

    private static void Replace<T>(List<LabelElement> list, T? value, int nth, bool atEnd, T? placedByApp) where T : LabelElement
    {
        int i = -1;
        for (int k = 0, seen = 0; k < list.Count; k++)
            if (list[k] is T && seen++ == nth) { i = k; break; }
        if (value is null)
        {
            if (i >= 0) list.RemoveAt(i);
        }
        else if (i >= 0)
        {
            list[i] = value;
        }
        else
        {
            LabelElement added = placedByApp is null ? value : value.Placed(placedByApp.Bounds, (float)placedByApp.Rotation);
            if (atEnd) list.Add(added); else list.Insert(0, added);
        }
    }

    /// <summary>
    /// With <see cref="AutoArrange"/> on: the main elements in the boxes the app's layout gives them (an
    /// element the layout leaves out, such as an empty text, gets the whole label inside the margin).
    /// Otherwise the label as it is.
    /// </summary>
    public LabelDocument Arranged()
    {
        if (!AutoArrange) return this;
        var scene = AutoLayout.Arrange(Content(s => s), (float)WidthMm, (float)HeightMm, out _);
        float pad = (float)PaddingMm;
        var whole = new RectangleF(pad, pad, Math.Max(0, (float)WidthMm - 2 * pad), Math.Max(0, (float)HeightMm - 2 * pad));
        SceneItem? Box<T>() where T : SceneItem => scene.Items.OfType<T>().FirstOrDefault();
        LabelElement Place(LabelElement e, SceneItem? item) =>
            item is null ? e.Placed(whole, 0) : e.Placed(item.BoundsMm, item.Rotation);

        TextElement? text = MainText;
        CodeElement? code = MainCode;
        PictureElement? picture = MainPicture;
        var list = Elements.Select(e =>
            ReferenceEquals(e, text) ? Place(e, Box<SceneText>())
            : ReferenceEquals(e, code) ? Place(e, Box<SceneCode>())
            : ReferenceEquals(e, picture) ? Place(e, Box<ScenePicture>())
            : e).ToList();
        var arranged = this with { Elements = list };
        return arranged == this ? this : arranged;
    }

    /// <summary>
    /// True when <paramref name="b"/> is <paramref name="a"/> with only words of a text or the content of a
    /// code changed (and, on a label the app arranges, the places that follows from): typing, which undo
    /// merges into one step per word or so.
    /// </summary>
    public static bool DiffersOnlyInTyping(LabelDocument a, LabelDocument b)
    {
        if (a.Elements.Count != b.Elements.Count) return false;
        var typed = a.Elements.Select((e, i) => (e, b.Elements[i]) switch
        {
            (TextElement x, TextElement y) => x with { Text = y.Text },
            (CodeElement x, CodeElement y) => x with { Data = y.Data },
            _ => e,
        }).ToList();
        return (a with { Elements = typed }).Arranged() == b;
    }

    /// <summary>True if a text or code on the label has {counter}, so every copy is different.</summary>
    public bool UsesCounter => Elements.Any(e => e switch
    {
        TextElement t => LabelVariables.UsesCounter(t.Text),
        CodeElement c => LabelVariables.UsesCounter(c.Data),
        _ => false,
    });

    /// <summary>
    /// The names in braces on the label that are no variable and not among <paramref name="columns"/>: the
    /// list columns the label needs that a row with those columns would not fill.
    /// </summary>
    public IReadOnlyList<string> MissingFields(IEnumerable<string> columns)
    {
        var row = columns.ToDictionary(c => c, _ => "", StringComparer.OrdinalIgnoreCase);
        return [.. Elements.SelectMany(e => e switch
        {
            TextElement t => LabelVariables.UnknownNames(t.Text, row),
            CodeElement c => LabelVariables.UnknownNames(c.Data, row),
            _ => [],
        }).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>The label to draw, for <paramref name="now"/> and the next counter number, without a list row.</summary>
    public LabelScene ToScene(DateTime now) => ToScene(now, CounterNext, null, out _);

    /// <summary>
    /// The label to draw: variables filled in for the moment, the copy's counter number and the list row.
    /// Arranged by the app, it is laid out from the filled-in content (a longer code may need a larger
    /// square); arranged by hand, every element is drawn in its own box.
    /// </summary>
    /// <param name="codeProblem">Why the code is not on the label when the app arranges it, or null.</param>
    public LabelScene ToScene(DateTime now, int counter, IReadOnlyDictionary<string, string>? fields, out string? codeProblem)
    {
        string Expand(string s) => LabelVariables.Expand(s, now, counter, fields: fields);
        if (AutoArrange)
        {
            // The app lays out the main text, code and picture; anything added besides keeps its own box, on top.
            var arranged = AutoLayout.Arrange(Content(Expand), (float)WidthMm, (float)HeightMm, out codeProblem);
            LabelElement?[] main = [MainText, MainCode, MainPicture];
            var extra = Elements.Where(e => !main.Any(m => ReferenceEquals(m, e))).Select(e => ToItem(e, Expand)).OfType<SceneItem>();
            return arranged with { Items = [.. arranged.Items, .. extra] };
        }

        codeProblem = null;
        var items = Elements.Select(e => ToItem(e, Expand)).OfType<SceneItem>().ToList();
        return new LabelScene((float)WidthMm, (float)HeightMm, Invert, Border, items);
    }

    /// <summary>One element as drawn in its own box, texts passed through <paramref name="expand"/>; null if it shows nothing.</summary>
    private static SceneItem? ToItem(LabelElement e, Func<string, string> expand) => e switch
    {
        { Hidden: true } => null,
        TextElement t => SceneText.Of(t, expand(t.Text), (float)t.Rotation),
        CodeElement c when c.CodeType != CodeType.None => new SceneCode(c.Bounds, (float)c.Rotation, c.CodeType, expand(c.Data)),
        PictureElement p when PictureCache.Get(p.Picture) is Image image => new ScenePicture(p.Bounds, (float)p.Rotation, image, p.Dither, p.Brightness),
        ShapeElement s => new SceneShape(s.Bounds, (float)s.Rotation, s.Shape, (float)s.StrokeMm, s.Filled, s.Rounded,
            s.Dash, s.StartArrow, s.EndArrow, s.Pattern),
        _ => null,
    };

    /// <summary>The main text, code and picture as the app's layout takes them, texts passed through <paramref name="expand"/>.</summary>
    private LabelContent Content(Func<string, string> expand)
    {
        // A hidden main element is left out of the layout, as if it were not there.
        var text = MainText is { Hidden: false } t ? t : new TextElement { Text = "" };
        var code = MainCode is { Hidden: false } c ? c : null;
        var picture = MainPicture is { Hidden: false } p ? PictureCache.Get(p.Picture) : null;
        return new LabelContent(expand(text.Text), text.FontFamily, text.Bold, (float)text.FontSizePt, text.AutoFit,
            Align(text.HAlign), Align(text.VAlign), (float)PaddingMm, Border, Invert, Rotate90,
            code?.CodeType ?? CodeType.None, code is null ? null : expand(code.Data), picture, MainPicture?.Dither ?? true,
            text.Italic, text.Underline, (float)text.LineSpacing, (float)text.LetterSpacing, MainPicture?.Brightness ?? 0,
            text.Inverted);
    }

    private static StringAlignment Align(int value) => (StringAlignment)Math.Clamp(value, 0, 2);
}

/// <summary>
/// Which element of each kind the window's cards edit: the n-th text, code, picture and shape on the label
/// (0 = the first, the default). Clicking an element on the label makes it the one its card edits.
/// The shape card changes its shape on the label itself, so <see cref="LabelDocument.WithEdited"/> leaves shapes be.
/// </summary>
public readonly record struct EditTargets(int Text, int Code, int Picture, int Shape = 0);

/// <summary>
/// Pictures stored in labels (base64 PNG), decoded once and kept as long as the text they came from:
/// the preview redraws on every key press, and a list prints the same picture on every label.
/// The images are shared: never dispose one.
/// </summary>
public static class PictureCache
{
    private static readonly ConditionalWeakTable<string, Bitmap> Decoded = [];

    /// <summary>The picture, or null if there is none or it cannot be read.</summary>
    public static Bitmap? Get(string? base64)
    {
        if (string.IsNullOrEmpty(base64)) return null;
        if (Decoded.TryGetValue(base64, out var image)) return image;
        image = LabelDocument.DecodePicture(base64);
        if (image is not null) Decoded.AddOrUpdate(base64, image);
        return image;
    }
}
