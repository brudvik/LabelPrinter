using System.Text.Json;

namespace LabelPrinter;

/// <summary>
/// Elements on the clipboard: written as JSON (the same as in a .label file) under the app's own format,
/// so they can be pasted into another label, or another window of the app; and placed when pasted, so a
/// copy never lands exactly on the elements it came from and its groups stay groups of their own.
/// </summary>
public static class ElementClipboard
{
    /// <summary>The clipboard format the app's elements are stored under.</summary>
    public const string Format = "LabelPrinter.Elements";

    /// <summary>How far (mm) a paste moves down and right when the same place is taken.</summary>
    public const float Step = 2f;

    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Write(IEnumerable<LabelElement> elements) => JsonSerializer.Serialize(elements.ToArray(), Json);

    /// <summary>The elements in <paramref name="json"/>, or null when it holds none (or is not the app's).</summary>
    public static LabelElement[]? Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<LabelElement[]>(json, Json) is { Length: > 0 } e ? e : null; }
        catch (JsonException) { return null; }
    }

    /// <summary>
    /// The pasted elements ready to add on top of <paramref name="existing"/>: shown, with new group numbers
    /// (members of one group stay together), and moved by <see cref="Step"/> mm down and right for as long
    /// as the first of them would lie exactly where an element already is (while it still fits on the label).
    /// </summary>
    public static List<LabelElement> Placed(IReadOnlyList<LabelElement> existing, IReadOnlyList<LabelElement> pasted, SizeF label)
    {
        int next = existing.Count == 0 ? 1 : existing.Max(e => e.Group) + 1;
        var groups = new Dictionary<int, int>();
        var list = pasted.Select(e => e with
        {
            Hidden = false,
            Locked = false, // a copy is to be placed, so it can be moved
            Group = e.Group == 0 ? 0 : groups.TryGetValue(e.Group, out int g) ? g : groups[e.Group] = next++,
        }).ToList();
        if (list.Count == 0) return list;
        var box = SelectionBox.Around(list);
        float dx = 0;
        bool Taken(float d) => existing.Any(e => Math.Abs((float)e.X - ((float)list[0].X + d)) < 0.05f
                                                  && Math.Abs((float)e.Y - ((float)list[0].Y + d)) < 0.05f);
        while (Taken(dx) && box.Right + dx + Step <= label.Width && box.Bottom + dx + Step <= label.Height) dx += Step;
        if (dx == 0) return LayerOrder.Normalize(list);
        return LayerOrder.Normalize([.. list.Select(e => e.Placed(ElementDrag.Move(e.Bounds, new SizeF(dx, dx)), (float)e.Rotation))]);
    }
}
