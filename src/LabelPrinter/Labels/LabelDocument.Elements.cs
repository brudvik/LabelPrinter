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

    /// <summary>
    /// The label with its main text, code and picture replaced (null takes one away, a new one is added:
    /// a code or picture under the texts, a text on top), then placed again if the app arranges the label.
    /// The elements passed keep their boxes; a new one on a label arranged by hand gets the box the app
    /// would give it.
    /// </summary>
    public LabelDocument WithMain(TextElement? text, CodeElement? code, PictureElement? picture)
    {
        var list = Elements.ToList();
        var placedByApp = AutoArrange ? null : (this with { AutoArrange = true, Elements = ElementList.Empty }).WithMain(text, code, picture);
        Replace(list, text, atEnd: true, placedByApp?.MainText);
        Replace(list, code, atEnd: false, placedByApp?.MainCode);
        Replace(list, picture, atEnd: false, placedByApp?.MainPicture);
        return (this with { Elements = list }).Arranged();
    }

    private static void Replace<T>(List<LabelElement> list, T? value, bool atEnd, T? placedByApp) where T : LabelElement
    {
        int i = list.FindIndex(e => e is T);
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
    /// True when <paramref name="b"/> is <paramref name="a"/> with only the main text's words or the main
    /// code's content changed: typing, which undo merges into one step per word or so.
    /// </summary>
    public static bool DiffersOnlyInTyping(LabelDocument a, LabelDocument b)
    {
        var text = a.MainText is { } t && b.MainText is { } bt ? t with { Text = bt.Text } : a.MainText;
        var code = a.MainCode is { } c && b.MainCode is { } bc ? c with { Data = bc.Data } : a.MainCode;
        return a.WithMain(text, code, a.MainPicture) == b;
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
            return AutoLayout.Arrange(Content(Expand), (float)WidthMm, (float)HeightMm, out codeProblem);

        codeProblem = null;
        var items = Elements.Select(e => e switch
        {
            TextElement t => new SceneText(t.Bounds, (float)t.Rotation, Expand(t.Text), t.FontFamily, t.Bold,
                (float)t.FontSizePt, t.AutoFit, Align(t.HAlign), Align(t.VAlign)),
            CodeElement c when c.CodeType != CodeType.None => new SceneCode(c.Bounds, (float)c.Rotation, c.CodeType, Expand(c.Data)),
            PictureElement p when PictureCache.Get(p.Picture) is Image image => new ScenePicture(p.Bounds, (float)p.Rotation, image, p.Dither),
            _ => (SceneItem?)null,
        }).OfType<SceneItem>().ToList();
        return new LabelScene((float)WidthMm, (float)HeightMm, Invert, Border, items);
    }

    /// <summary>The main text, code and picture as the app's layout takes them, texts passed through <paramref name="expand"/>.</summary>
    private LabelContent Content(Func<string, string> expand)
    {
        var text = MainText ?? new TextElement();
        var code = MainCode;
        var picture = MainPicture is { } p ? PictureCache.Get(p.Picture) : null;
        return new LabelContent(expand(text.Text), text.FontFamily, text.Bold, (float)text.FontSizePt, text.AutoFit,
            Align(text.HAlign), Align(text.VAlign), (float)PaddingMm, Border, Invert, Rotate90,
            code?.CodeType ?? CodeType.None, code is null ? null : expand(code.Data), picture, MainPicture?.Dither ?? true);
    }

    private static StringAlignment Align(int value) => (StringAlignment)Math.Clamp(value, 0, 2);
}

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
