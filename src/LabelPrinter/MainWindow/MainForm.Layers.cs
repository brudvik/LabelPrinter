namespace LabelPrinter;

/// <summary>
/// Layers: every thing on the label is a layer, the list order is which lies in front. The layers card
/// panel (always in view at the bottom of the text column) lists them topmost first (click to choose, the eye to show or hide, drag to move in front or behind);
/// Format › Order and the label's right-click menu move the chosen one. Hiding or moving a layer hands
/// the layout over to the user, as moving on the label does, so nothing else jumps.
/// </summary>
public sealed partial class MainForm
{
    private Card? _layersCard;
    private LayerList? _layers;
    private Panel? _layersPanel;

    /// <summary>The layers panel's height (logical pixels) when the settings hold none.</summary>
    private const int DefaultLayersHeight = 220;

    /// <summary>
    /// The layers panel: a card that fills the bottom of the text column, its rows scrolling inside it when
    /// there are more than fit.
    /// </summary>
    private Control BuildLayersPanel()
    {
        _layersCard = new Card(Strings.LayersHeader, Icons.Layers, _icons, collapsible: false, fill: true)
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty,
        };
        _layers = new LayerList(_icons.Glyph(Icons.Preview), _icons.Glyph(Icons.EyeOff, Theme.TextSecondary)) { Font = Font };
        var rows = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card, Margin = new Padding(0, Px(2), 0, 0) };
        rows.Controls.Add(_layers);
        _layersCard.Body.Controls.Add(rows);
        _layersPanel = new Panel
        {
            Dock = DockStyle.Bottom, Height = Px(DefaultLayersHeight), BackColor = Theme.Surface,
            Padding = new Padding(Px(12), 0, 0, Px(12)),
        };
        // The rows scroll with a bar at the column's right edge, a small gap from the card, just where the
        // cards' own bar is above, so the two line up. Docked outermost first: bar, gap, card.
        _layersBar = new VScrollBar { Dock = DockStyle.Right, Visible = false };
        _layersPanel.Controls.Add(_layersCard);
        _layersPanel.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Px(4), BackColor = Theme.Surface });
        _layersPanel.Controls.Add(_layersBar);
        rows.Resize += (_, _) => LayoutLayerRows(rows);
        _layers.SizeChanged += (_, _) => LayoutLayerRows(rows);
        _layersBar.ValueChanged += (_, _) => _layers.Top = -_layersBar.Value;
        _layers.MouseWheel += (_, e) => ScrollLayers(-e.Delta / 120 * 3 * _layers.RowHeightPx);
        // Rows are shown topmost first; the label's list has the topmost last.
        int ElementIndex(int row) => _arrangement.Elements.Count - 1 - row;
        _layers.RowClicked += row => { SelectElement(KeyOf(_arrangement, ElementIndex(row))); _preview.Focus(); };
        _layers.EyeClicked += row => ToggleHidden(ElementIndex(row));
        _layers.RowMoved += (from, to) => MoveLayer(ElementIndex(from), ElementIndex(to));
        return _layersPanel;
    }

    private VScrollBar? _layersBar;

    /// <summary>The rows as wide as their pane; the bar shown, and sized, only when they do not all fit.</summary>
    private void LayoutLayerRows(Panel rows)
    {
        if (_layers is null || _layersBar is null) return;
        int view = rows.ClientSize.Height, height = _layers.Height;
        bool scroll = height > view && view > 0;
        _layersBar.Visible = scroll;
        _layers.Width = rows.ClientSize.Width;
        if (scroll)
        {
            _layersBar.Maximum = height - 1;
            _layersBar.LargeChange = view;
            _layersBar.SmallChange = _layers.RowHeightPx;
            _layersBar.Value = Math.Min(_layersBar.Value, height - view);
        }
        else _layersBar.Value = 0;
        _layers.Top = -_layersBar.Value;
    }

    /// <summary>Scrolls the rows by <paramref name="pixels"/> (down when positive), within their length.</summary>
    private void ScrollLayers(int pixels)
    {
        if (_layersBar is not { Visible: true } bar) return;
        bar.Value = Math.Clamp(bar.Value + pixels, 0, Math.Max(0, bar.Maximum - bar.LargeChange + 1));
    }

    /// <summary>Scrolls so row <paramref name="row"/> is in view (the chosen layer, chosen on the label).</summary>
    private void ScrollLayerIntoView(int row)
    {
        if (_layers is null || _layersBar is not { Visible: true } bar || row < 0) return;
        int top = row * _layers.RowHeightPx, bottom = top + _layers.RowHeightPx;
        if (top < bar.Value) ScrollLayers(top - bar.Value);
        else if (bottom > bar.Value + bar.LargeChange) ScrollLayers(bottom - bar.Value - bar.LargeChange);
    }

    /// <summary>The layers panel's height in logical pixels, to remember between runs.</summary>
    private int LayersPanelHeight
    {
        get => _layersPanel is null ? DefaultLayersHeight : (int)Math.Round(_layersPanel.Height * 96f / DeviceDpi);
        set { if (_layersPanel is not null && value > 0) _layersPanel.Height = Px(value); }
    }

    /// <summary>The layers list as the label is now: names, kinds, hidden or not, which is chosen.</summary>
    private void UpdateLayers()
    {
        if (_layers is null || _layersCard is null) return;
        var doc = _arrangement;
        int chosen = IndexOf(doc, _selection);
        _layers.Rows = [.. doc.Elements.Select((e, i) => new LayerList.Row(LayerIcon(e), LayerName(e), e.Hidden, i == chosen)).Reverse()];
        if (chosen >= 0) ScrollLayerIntoView(doc.Elements.Count - 1 - chosen);
        int hidden = doc.Elements.Count(e => e.Hidden);
        _layersCard.Badge = hidden > 0 ? string.Format(Strings.LayersSummaryHidden, doc.Elements.Count, hidden)
            : string.Format(Strings.LayersSummary, doc.Elements.Count);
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

    /// <summary>Shows or hides layer <paramref name="index"/> (neither drawn nor printed while hidden).</summary>
    private void ToggleHidden(int index)
    {
        var doc = CurrentDocument() with { AutoArrange = false };
        if (index < 0 || index >= doc.Elements.Count) return;
        var list = doc.Elements.ToList();
        list[index] = list[index] with { Hidden = !list[index].Hidden };
        _arrangement = doc with { Elements = list };
        UpdateArrangeCommands();
        UpdatePreview();
        UpdateTitle();
    }

    /// <summary>
    /// Moves layer <paramref name="from"/> to place <paramref name="to"/> in the label's list (later lies in
    /// front). The chosen element and what each card edits stay the same things, wherever they end up.
    /// </summary>
    private void MoveLayer(int from, int to)
    {
        var doc = CurrentDocument() with { AutoArrange = false };
        int count = doc.Elements.Count;
        if (from < 0 || from >= count) return;
        to = Math.Clamp(to, 0, count - 1);
        if (to == from) return;
        var chosen = IndexOf(doc, _selection) is var s and >= 0 ? doc.Elements[s] : null;
        LabelElement?[] edited = [doc.Nth<TextElement>(_editing.Text), doc.Nth<CodeElement>(_editing.Code),
            doc.Nth<PictureElement>(_editing.Picture), doc.Nth<ShapeElement>(_editing.Shape)];
        var list = doc.Elements.ToList();
        var moving = list[from];
        list.RemoveAt(from);
        list.Insert(to, moving);
        var moved = doc with { Elements = list };

        // Find the same element objects in the new order (by reference: two equal elements are still two).
        int NewIndex(LabelElement? e) => e is null ? -1 : list.FindIndex(x => ReferenceEquals(x, e));
        int NthOf(LabelElement? e) => NewIndex(e) is var i and >= 0 ? KeyOf(moved, i).Nth : 0;
        _editing = new EditTargets(NthOf(edited[0]), NthOf(edited[1]), NthOf(edited[2]), NthOf(edited[3]));
        _selection = NewIndex(chosen) is var c and >= 0 ? KeyOf(moved, c) : null;
        RefillCards(moved);
        UpdateArrangeCommands();
        UpdateElementCommands();
        UpdatePreview();
        UpdateTitle();
    }

    /// <summary>Moves the chosen layer: +1 one step forward, −1 back, or all the way (int.MaxValue / int.MinValue).</summary>
    private void MoveSelected(int steps)
    {
        int index = IndexOf(CurrentDocument(), _selection);
        if (index < 0) return;
        long to = (long)index + steps;
        MoveLayer(index, (int)Math.Clamp(to, 0, int.MaxValue));
    }

    /// <summary>The order commands (front, forward, backward, back), for a menu; each call makes new items.</summary>
    private ToolStripItem[] OrderItems(bool shortcuts)
    {
        ToolStripMenuItem Item(string text, IconGlyph icon, int steps, Keys keys)
        {
            var item = new ToolStripMenuItem(text, _icons.Glyph(icon), (_, _) => MoveSelected(steps));
            if (shortcuts) item.ShortcutKeys = keys;
            _elementCommands.Add(item);
            return item;
        }
        ToolStripItem[] items = [
            Item(Strings.OrderToFront, Icons.ToFront, int.MaxValue, Keys.Control | Keys.Shift | Keys.PageUp),
            Item(Strings.OrderForward, Icons.Forward, 1, Keys.Control | Keys.PageUp),
            Item(Strings.OrderBackward, Icons.Backward, -1, Keys.Control | Keys.PageDown),
            Item(Strings.OrderToBack, Icons.ToBack, int.MinValue, Keys.Control | Keys.Shift | Keys.PageDown),
        ];
        UpdateElementCommands();
        return items;
    }

    /// <summary>
    /// The label's right-click menu: a right click chooses what is under the pointer, then offers what can
    /// be done with it.
    /// </summary>
    private void WireCanvasMenu()
    {
        var hide = new ToolStripMenuItem(Strings.LayerHide, _icons.Glyph(Icons.EyeOff), (_, _) =>
        {
            if (IndexOf(CurrentDocument(), _selection) is var i and >= 0) ToggleHidden(i);
        });
        _elementCommands.Add(hide);
        var duplicate = new ToolStripMenuItem(Strings.MenuDuplicate, _icons.Glyph(Icons.Copy), (_, _) => DuplicateSelected())
            { ShortcutKeyDisplayString = "Ctrl+D" };
        var delete = new ToolStripMenuItem(Strings.MenuDeleteElement, _icons.Glyph(Icons.Delete), (_, _) => DeleteSelected())
            { ShortcutKeyDisplayString = "Del" };
        _elementCommands.AddRange([duplicate, delete]);
        var menu = new ContextMenuStrip { ImageScalingSize = IconSize, Font = Font };
        menu.Items.AddRange([duplicate, delete, new ToolStripSeparator(), .. OrderItems(shortcuts: false), new ToolStripSeparator(), hide]);
        _preview.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            var doc = CurrentDocument();
            int touched = ElementHit.Topmost(doc.Elements, ToMm(e.Location), HandleReach / PixelsPerMm);
            SelectElement(touched >= 0 ? KeyOf(doc, touched) : null);
            if (touched >= 0) menu.Show(_preview, e.Location);
        };
    }
}
