namespace LabelPrinter;

/// <summary>
/// What can be done with what is chosen, one element or several: duplicate, delete, hide, move in front or
/// behind, group (Ctrl+G) and ungroup (Ctrl+Shift+G). Each is one undo step.
/// </summary>
public sealed partial class MainForm
{
    private readonly List<ToolStripItem> _groupCommands = [];   // need two or more chosen
    private readonly List<ToolStripItem> _ungroupCommands = []; // need a group among the chosen

    /// <summary>Group and Ungroup, for a menu; each call makes new items.</summary>
    private ToolStripItem[] GroupItems(bool shortcuts)
    {
        var group = new ToolStripMenuItem(Strings.MenuGroup, _icons.Glyph(Icons.Layers), (_, _) => GroupSelected());
        var ungroup = new ToolStripMenuItem(Strings.MenuUngroup, null, (_, _) => UngroupSelected());
        if (shortcuts)
        {
            group.ShortcutKeys = Keys.Control | Keys.G;
            ungroup.ShortcutKeys = Keys.Control | Keys.Shift | Keys.G;
        }
        _groupCommands.Add(group);
        _ungroupCommands.Add(ungroup);
        UpdateElementCommands();
        return [group, ungroup];
    }

    /// <summary>Copies of what is chosen, a little down and right, on top and chosen; a copied group is a new group.</summary>
    private void DuplicateSelected()
    {
        var doc = CurrentDocument() with { AutoArrange = false };
        var chosen = SelectedIndices(doc);
        if (chosen.Count == 0) return;
        int primary = IndexOf(doc, _selection);
        int nextGroup = doc.Elements.Count == 0 ? 1 : doc.Elements.Max(e => e.Group) + 1;
        var newGroups = new Dictionary<int, int>();
        var copies = chosen.Select(i =>
        {
            var e = doc.Elements[i];
            int g = e.Group == 0 ? 0 : newGroups.TryGetValue(e.Group, out int n) ? n : newGroups[e.Group] = nextGroup++;
            return e.Placed(ElementDrag.Move(e.Bounds, new SizeF(2, 2)), (float)e.Rotation) with { Group = g };
        }).ToList();
        var list = new List<LabelElement>([.. doc.Elements, .. LayerOrder.Normalize(copies)]);
        var after = doc with { Elements = list };
        int first = doc.Elements.Count;
        _selected = [];
        _arrangement = after;
        int copyOfPrimary = chosen.IndexOf(primary) is var k and >= 0 ? first + k : list.Count - 1;
        var key = KeyOf(after, copyOfPrimary);
        _editing = EditingFor(key.Kind, key.Nth);
        RefillCards(after);
        SelectMany(after, Enumerable.Range(first, copies.Count), copyOfPrimary);
        UpdateArrangeCommands();
        UpdatePreview();
        UpdateTitle();
    }

    /// <summary>Takes what is chosen off the label; the cards then show what is left.</summary>
    private void DeleteSelected()
    {
        var doc = CurrentDocument();
        var chosen = SelectedIndices(doc);
        if (chosen.Count == 0) return;
        var list = doc.Elements.Where((_, i) => !chosen.Contains(i)).ToList();
        _selection = null;
        RefillCards((doc with { Elements = LayerOrder.Normalize(list) }).Arranged());
        UpdateElementCommands();
        UpdatePreview();
        UpdateTitle();
    }

    /// <summary>What Delete takes away, in words: the element, the elements, or the group (when one group is chosen whole).</summary>
    private string DeleteText(LabelDocument doc)
    {
        var chosen = SelectedIndices(doc);
        if (chosen.Count <= 1) return Strings.MenuDeleteElement;
        int g = doc.Elements[chosen[0]].Group;
        bool oneGroup = g != 0 && LayerOrder.GroupOf(doc.Elements, chosen[0]).SequenceEqual(chosen);
        return oneGroup ? Strings.MenuDeleteGroup : Strings.MenuDeleteElements;
    }

    /// <summary>Hides what is chosen (shows it again if all of it was hidden).</summary>
    private void HideSelected()
    {
        var doc = CurrentDocument() with { AutoArrange = false };
        var chosen = SelectedIndices(doc);
        if (chosen.Count == 0) return;
        SetHidden(doc, chosen, !chosen.All(i => doc.Elements[i].Hidden));
    }

    /// <summary>Shows or hides the elements at <paramref name="indices"/> (neither drawn nor printed while hidden).</summary>
    private void SetHidden(LabelDocument doc, IEnumerable<int> indices, bool hidden)
    {
        var list = doc.Elements.ToList();
        foreach (int i in indices) list[i] = list[i] with { Hidden = hidden };
        _arrangement = doc with { AutoArrange = false, Elements = list };
        UpdateArrangeCommands();
        UpdatePreview();
        UpdateTitle();
    }

    /// <summary>Moves what is chosen in front of or behind the rest.</summary>
    private void MoveSelected(OrderMove move)
    {
        var doc = CurrentDocument();
        var chosen = SelectedIndices(doc);
        if (chosen.Count > 0) ApplyOrder(doc, LayerOrder.Move(doc.Elements, chosen, move));
    }

    /// <summary>Makes what is chosen one group (it then stays chosen, whole).</summary>
    private void GroupSelected()
    {
        var doc = CurrentDocument();
        var chosen = SelectedIndices(doc);
        if (chosen.Count >= 2) ApplyOrder(doc, LayerOrder.Group(doc.Elements, chosen));
    }

    /// <summary>Breaks up the groups among what is chosen; the members stay chosen.</summary>
    private void UngroupSelected()
    {
        var doc = CurrentDocument();
        var chosen = SelectedIndices(doc);
        if (chosen.Any(i => doc.Elements[i].Group != 0)) ApplyOrder(doc, LayerOrder.Ungroup(doc.Elements, chosen));
    }

    /// <summary>The order commands (front, forward, backward, back), for a menu; each call makes new items.</summary>
    private ToolStripItem[] OrderItems(bool shortcuts)
    {
        ToolStripMenuItem Item(string text, IconGlyph icon, OrderMove move, Keys keys)
        {
            var item = new ToolStripMenuItem(text, _icons.Glyph(icon), (_, _) => MoveSelected(move));
            if (shortcuts) item.ShortcutKeys = keys;
            _elementCommands.Add(item);
            return item;
        }
        ToolStripItem[] items = [
            Item(Strings.OrderToFront, Icons.ToFront, OrderMove.ToFront, Keys.Control | Keys.Shift | Keys.PageUp),
            Item(Strings.OrderForward, Icons.Forward, OrderMove.Forward, Keys.Control | Keys.PageUp),
            Item(Strings.OrderBackward, Icons.Backward, OrderMove.Backward, Keys.Control | Keys.PageDown),
            Item(Strings.OrderToBack, Icons.ToBack, OrderMove.ToBack, Keys.Control | Keys.Shift | Keys.PageDown),
        ];
        UpdateElementCommands();
        return items;
    }

    /// <summary>
    /// The right-click menu, on the label and in the layers list: a right click on something not chosen
    /// chooses it (its group); on what is chosen it keeps the choice. The menu then offers what can be done
    /// with it: Group when several are chosen, Ungroup when a group is (only the one that applies shows).
    /// </summary>
    private void WireCanvasMenu()
    {
        var hide = new ToolStripMenuItem(Strings.LayerHide, _icons.Glyph(Icons.EyeOff), (_, _) => HideSelected());
        var duplicate = new ToolStripMenuItem(Strings.MenuDuplicate, _icons.Glyph(Icons.Copy), (_, _) => DuplicateSelected())
            { ShortcutKeyDisplayString = "Ctrl+D" };
        var delete = new ToolStripMenuItem(Strings.MenuDeleteElement, _icons.Glyph(Icons.Delete), (_, _) => DeleteSelected())
            { ShortcutKeyDisplayString = "Del" };
        _elementCommands.AddRange([hide, duplicate, delete]);
        var menu = new ContextMenuStrip { ImageScalingSize = IconSize, Font = Font };
        var groupItems = GroupItems(shortcuts: false);
        menu.Items.AddRange([.. groupItems, new ToolStripSeparator(), duplicate, delete,
            new ToolStripSeparator(), .. OrderItems(shortcuts: false),
            new ToolStripMenuItem(Strings.MenuAlign, _icons.Glyph(Icons.ObjectLeft), AlignItems()),
            new ToolStripMenuItem(Strings.MenuTurn, _icons.Glyph(Icons.Rotate), TurnItems(shortcuts: false)),
            new ToolStripSeparator(), hide]);
        menu.Opening += (_, _) =>
        {
            UpdateElementCommands();
            foreach (var item in groupItems) item.Visible = item.Enabled; // only Group or Ungroup, whichever applies
            delete.Text = DeleteText(CurrentDocument());
            menu.Items[groupItems.Length].Visible = groupItems.Any(i => i.Visible);
        };
        _preview.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            var doc = CurrentDocument();
            var p = ToMm(e.Location);
            var chosen = SelectedIndices(doc);
            int touched = ElementHit.Topmost(doc.Elements, p, HandleReach / PixelsPerMm);
            // Inside the box round several chosen elements counts as on them, even between them.
            bool onChoice = chosen.Contains(touched) || (chosen.Count > 1 && SelectionBox.Around(chosen.Select(i => doc.Elements[i])).Contains(p));
            if (!onChoice)
            {
                if (touched < 0) { SelectElement(null); return; }
                SelectWithGroup(doc, touched);
            }
            menu.Show(_preview, e.Location);
        };
        _layers!.RowRightClicked += (row, at) =>
        {
            var doc = CurrentDocument();
            var elements = RowElements(doc, row);
            if (elements.Count == 0) return;
            if (!elements.All(SelectedIndices(doc).Contains))
            {
                if (_layerRows[row].Element < 0) SelectMany(doc, elements, elements[^1]);
                else SelectElement(KeyOf(doc, elements[0]));
            }
            menu.Show(_layers, at);
        };
    }
}
