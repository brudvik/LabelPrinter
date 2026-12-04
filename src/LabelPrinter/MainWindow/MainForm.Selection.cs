namespace LabelPrinter;

/// <summary>
/// What is chosen on the label: one element or several (Shift- or Ctrl-click, a selection rectangle,
/// Ctrl+A), a group always whole. The last one chosen is the one the cards edit. Kept by kind and place
/// among its kind, so it stays right when the cards add or remove an element; re-found by the elements
/// themselves after the order changes.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>The chosen elements; the last is the one the cards edit.</summary>
    private List<(Type Kind, int Nth)> _selected = [];

    /// <summary>The one the cards edit (the last chosen), or none. Setting it chooses that element alone.</summary>
    private (Type Kind, int Nth)? _selection
    {
        get => _selected.Count > 0 ? _selected[^1] : null;
        set => _selected = value is { } key ? [key] : [];
    }

    // A selection rectangle being dragged on empty label, in mm; with Shift or Ctrl it adds to the choice.
    private PointF? _bandStart;
    private PointF _bandEnd;
    private bool _bandAdds;

    /// <summary>The chosen elements' places in <paramref name="d"/>'s list, back to front.</summary>
    private List<int> SelectedIndices(LabelDocument d) =>
        [.. _selected.Select(k => IndexOf(d, k)).Where(i => i >= 0).Distinct().Order()];

    /// <summary>
    /// What is chosen and may move: locked elements stay chosen (to change or unlock them) but are left out
    /// of dragging, sizing, turning, aligning and the position fields, and of the frame with the handles.
    /// </summary>
    private List<int> MovableIndices(LabelDocument d) => [.. SelectedIndices(d).Where(i => !d.Elements[i].Locked)];

    /// <summary>Chooses the elements at <paramref name="indices"/>; <paramref name="primary"/> (one of them, or −1) is the one the cards edit.</summary>
    private void SelectMany(LabelDocument doc, IEnumerable<int> indices, int primary)
    {
        var others = indices.Where(i => i != primary && i >= 0 && i < doc.Elements.Count).Distinct().Select(i => KeyOf(doc, i)).ToList();
        if (primary < 0 && others.Count > 0)
        {
            primary = IndexOf(doc, others[^1]);
            others.RemoveAt(others.Count - 1);
        }
        SelectElement(primary >= 0 ? KeyOf(doc, primary) : null);
        _selected.InsertRange(0, others);
        UpdateElementCommands();
        UpdateLayers();
        _preview.Invalidate();
    }

    /// <summary>Chooses the element at <paramref name="index"/>, with the rest of its group if it has one.</summary>
    private void SelectWithGroup(LabelDocument doc, int index) => SelectMany(doc, LayerOrder.GroupOf(doc.Elements, index), index);

    /// <summary>Shift/Ctrl-click: the element (its whole group) joins the choice, or leaves it if already in.</summary>
    private void ToggleInSelection(LabelDocument doc, int index, bool withGroup = true)
    {
        var group = withGroup ? LayerOrder.GroupOf(doc.Elements, index) : [index];
        var chosen = SelectedIndices(doc);
        int primary = IndexOf(doc, _selection);
        if (group.All(chosen.Contains))
        {
            chosen.RemoveAll(group.Contains);
            if (group.Contains(primary)) primary = chosen.Count > 0 ? chosen[^1] : -1;
        }
        else
        {
            chosen.AddRange(group);
            primary = index;
        }
        SelectMany(doc, chosen, primary);
    }

    /// <summary>Ctrl+A on the label: every shown element that is not locked.</summary>
    private void SelectAll()
    {
        var doc = CurrentDocument();
        var shown = Enumerable.Range(0, doc.Elements.Count).Where(i => !doc.Elements[i].Hidden && !doc.Elements[i].Locked).ToList();
        int primary = IndexOf(doc, _selection);
        SelectMany(doc, shown, shown.Contains(primary) ? primary : shown.LastOrDefault(-1));
    }

    /// <summary>The selection rectangle let go: what it touches is chosen (added to the choice with Shift or Ctrl).</summary>
    private void EndBand()
    {
        if (_bandStart is not { } start) return;
        _bandStart = null;
        var doc = CurrentDocument();
        var caught = SelectionBox.Caught(doc.Elements, SelectionBox.Between(start, _bandEnd))
            .SelectMany(i => LayerOrder.GroupOf(doc.Elements, i)).Distinct().ToList();
        if (_bandAdds) caught.AddRange(SelectedIndices(doc));
        if (caught.Count > 0 || !_bandAdds) SelectMany(doc, caught, _bandAdds ? IndexOf(doc, _selection) : -1);
        _preview.Invalidate();
    }

    /// <summary>
    /// Puts a new order (or grouping) of <paramref name="doc"/>'s elements on the label. The chosen elements
    /// and what each card edits stay the same things, wherever they end up; afterwards the cards show it.
    /// </summary>
    private void ApplyOrder(LabelDocument doc, List<LabelElement> list)
    {
        var chosen = SelectedIndices(doc).Select(i => doc.Elements[i]).ToList();
        var primary = IndexOf(doc, _selection) is var p and >= 0 ? doc.Elements[p] : null;
        LabelElement?[] edited = [doc.Nth<TextElement>(_editing.Text), doc.Nth<CodeElement>(_editing.Code),
            doc.Nth<PictureElement>(_editing.Picture), doc.Nth<ShapeElement>(_editing.Shape)];
        var after = doc with { AutoArrange = false, Elements = list };

        // The same element in the new list: the very object, or (when its group number changed) an equal one.
        int Find(LabelElement? e) => e is null ? -1
            : list.FindIndex(x => ReferenceEquals(x, e)) is var i and >= 0 ? i
            : list.FindIndex(x => x with { Group = 0 } == e with { Group = 0 });
        int NthOf(LabelElement? e) => Find(e) is var i and >= 0 ? KeyOf(after, i).Nth : 0;
        _editing = new EditTargets(NthOf(edited[0]), NthOf(edited[1]), NthOf(edited[2]), NthOf(edited[3]));
        var keys = chosen.Select(Find).Where(i => i >= 0).Select(i => KeyOf(after, i)).ToList();
        if (Find(primary) is var pi and >= 0)
        {
            keys.Remove(KeyOf(after, pi));
            keys.Add(KeyOf(after, pi));
        }
        _selected = keys;
        RefillCards(after);
        UpdateArrangeCommands();
        UpdateElementCommands();
        UpdatePreview();
        UpdateTitle();
    }
}
