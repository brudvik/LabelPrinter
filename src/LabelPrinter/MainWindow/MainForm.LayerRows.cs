namespace LabelPrinter;

/// <summary>
/// The rows of the layers list: every element, topmost first, and a group as one row that folds open to
/// its members (indented under it). A click chooses (Shift/Ctrl adds), the eye shows or hides (a whole group
/// at once), dragging a row moves it in front or behind; a single layer dropped among a group's members
/// joins it, dragged out it leaves it.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>What a row stands for: a group's own row (<paramref name="Element"/> −1) or one element.</summary>
    private sealed record LayerRowRef(int Group, int Element);

    private List<LayerRowRef> _layerRows = [];
    private readonly HashSet<int> _foldedGroups = [];

    /// <summary>The layers list as the label is now: names, kinds, groups, hidden or not, what is chosen.</summary>
    private void UpdateLayers()
    {
        if (_layers is null || _layersCard is null) return;
        // As the window shows it now, the cards' edits included, so a name follows the text as it is typed.
        var doc = _loading ? _arrangement : CurrentDocument();
        var list = doc.Elements;
        var chosen = SelectedIndices(doc).ToHashSet();
        var rows = new List<LayerList.Row>();
        var refs = new List<LayerRowRef>();
        var seen = new HashSet<int>();
        int primaryRow = -1, primary = IndexOf(doc, _selection);
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var e = list[i];
            int indent = 0;
            if (e.Group != 0)
            {
                if (seen.Add(e.Group))
                {
                    var members = LayerOrder.GroupOf(list, i);
                    bool folded = _foldedGroups.Contains(e.Group);
                    rows.Add(new LayerList.Row(_icons.Glyph(Icons.Layers, Theme.TextSecondary), string.Format(Strings.GroupName, members.Count),
                        members.All(m => list[m].Hidden), members.All(chosen.Contains), 0, !folded, members.All(m => list[m].Locked)));
                    refs.Add(new LayerRowRef(e.Group, -1));
                    if (folded && members.Contains(primary)) primaryRow = rows.Count - 1;
                }
                if (_foldedGroups.Contains(e.Group)) continue;
                indent = 1;
            }
            if (i == primary) primaryRow = rows.Count;
            rows.Add(new LayerList.Row(LayerIcon(e), LayerName(e), e.Hidden, chosen.Contains(i), indent, Locked: e.Locked));
            refs.Add(new LayerRowRef(e.Group, i));
        }
        _layerRows = refs;
        _layers.Rows = rows;
        ScrollLayerIntoView(primaryRow);
        int hidden = list.Count(e => e.Hidden);
        _layersCard.Badge = hidden > 0 ? string.Format(Strings.LayersSummaryHidden, list.Count, hidden)
            : string.Format(Strings.LayersSummary, list.Count);
    }

    /// <summary>The elements a row stands for: a group's members, or the one element.</summary>
    private List<int> RowElements(LabelDocument doc, int row)
    {
        if (row < 0 || row >= _layerRows.Count) return [];
        var r = _layerRows[row];
        return r.Element >= 0 ? (r.Element < doc.Elements.Count ? [r.Element] : [])
            : [.. Enumerable.Range(0, doc.Elements.Count).Where(i => doc.Elements[i].Group == r.Group)];
    }

    private void LayerRowClicked(int row)
    {
        var doc = CurrentDocument();
        var elements = RowElements(doc, row);
        if (elements.Count == 0) return;
        bool adds = (ModifierKeys & (Keys.Shift | Keys.Control)) != 0;
        bool groupRow = _layerRows[row].Element < 0;
        if (adds) ToggleInSelection(doc, elements[^1], withGroup: groupRow);
        else if (groupRow) SelectMany(doc, elements, elements[^1]);
        else SelectElement(KeyOf(doc, elements[0])); // a member alone, to work on it inside its group
        _preview.Focus();
    }

    private void LayerEyeClicked(int row)
    {
        var doc = CurrentDocument();
        var elements = RowElements(doc, row);
        if (elements.Count > 0) SetHidden(doc, elements, !elements.All(i => doc.Elements[i].Hidden));
    }

    private void LayerLockClicked(int row)
    {
        var doc = CurrentDocument();
        var elements = RowElements(doc, row);
        if (elements.Count > 0) SetLocked(doc, elements, !elements.All(i => doc.Elements[i].Locked));
    }

    private void LayerChevronClicked(int row)
    {
        if (row < 0 || row >= _layerRows.Count || _layerRows[row].Element >= 0) return;
        int g = _layerRows[row].Group;
        if (!_foldedGroups.Remove(g)) _foldedGroups.Add(g);
        UpdateLayers();
    }

    /// <summary>
    /// Row <paramref name="from"/> dropped in the gap above row <paramref name="gap"/> (the row count: at the
    /// bottom). It ends up behind the row above the gap and in front of the row below; dropped just under a
    /// group's row, a single layer joins that group.
    /// </summary>
    private void LayerRowMoved(int from, int gap)
    {
        var doc = CurrentDocument();
        var moving = RowElements(doc, from);
        if (moving.Count == 0) return;
        int after = -1;
        int? join = null;
        if (gap < _layerRows.Count)
        {
            var below = _layerRows[gap];
            after = below.Element >= 0 ? below.Element : RowElements(doc, gap).Max(); // a group's row: in front of all of it
            if (gap > 0 && _layerRows[gap - 1] is { Element: < 0 } above && below.Element >= 0 && below.Group == above.Group)
                join = above.Group; // just under the group's own row: among its members
        }
        if (moving.Contains(after)) return;
        var list = LayerOrder.MoveAfter(doc.Elements, moving, after);
        if (join is int g && moving.Count == 1)
        {
            var moved = doc.Elements[moving[0]];
            int at = list.FindIndex(x => x with { Group = 0 } == moved with { Group = 0 });
            if (at >= 0) list[at] = list[at] with { Group = g };
            list = LayerOrder.Normalize(list);
        }
        ApplyOrder(doc, list);
    }

    private Image LayerIcon(LabelElement e) => _icons.Glyph(e switch
    {
        TextElement => Icons.TextSection,
        CodeElement => Icons.QrCode,
        PictureElement => Icons.Image,
        ShapeElement { Shape: ShapeKind.Line } => Icons.Line,
        ShapeElement { Shape: ShapeKind.Rectangle } => Icons.Rectangle,
        _ => Icons.Ellipse,
    }, Theme.TextSecondary);

    /// <summary>A layer's name: what it says or holds, so two texts or codes can be told apart.</summary>
    private static string LayerName(LabelElement e) => e switch
    {
        TextElement t when !string.IsNullOrWhiteSpace(t.Text) => t.Text.Split('\n')[0].Trim(),
        TextElement => Strings.LayerEmptyText,
        CodeElement c when !string.IsNullOrWhiteSpace(c.Data) => $"{CodeName(c.CodeType)} · {c.Data}",
        CodeElement c => CodeName(c.CodeType),
        PictureElement => Strings.PictureHeader,
        ShapeElement { Shape: ShapeKind.Line } => Strings.InsertLine,
        ShapeElement { Shape: ShapeKind.Rectangle } => Strings.InsertRectangle,
        _ => Strings.InsertEllipse,
    };

    private static string CodeName(CodeType type) => type switch
    {
        CodeType.QrCode => Strings.CodeQr,
        CodeType.Code128 => Strings.CodeCode128,
        CodeType.Ean13 => Strings.CodeEan13,
        _ => Strings.CodeHeader,
    };
}
