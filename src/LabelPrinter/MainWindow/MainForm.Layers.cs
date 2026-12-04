namespace LabelPrinter;

/// <summary>
/// The layers panel, always in view at the bottom of the text column: a card holding the layers list
/// (see MainForm.LayerRows.cs for its rows), scrolled by a bar lined up with the cards' bar above, and
/// as high as the user last made it.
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
        _layers = new LayerList(_icons.Glyph(Icons.Preview), _icons.Glyph(Icons.EyeOff, Theme.TextSecondary),
            _icons.Glyph(Icons.ChevronDown, Theme.TextSecondary), _icons.Glyph(Icons.ChevronRight, Theme.TextSecondary))
        {
            Font = Font, Locks = (_icons.Glyph(Icons.LockClosed), _icons.Glyph(Icons.LockOpen, Theme.TextSecondary)),
        };
        var rows = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card, Margin = new Padding(0, Px(2), 0, 0) };
        rows.Controls.Add(_layers);
        _layersCard.Body.Controls.Add(rows);
        _layersPanel = new Panel
        {
            Dock = DockStyle.Bottom, Height = Px(DefaultLayersHeight), BackColor = Theme.Surface,
            Padding = new Padding(Px(Ribbon.SideGap), 0, 0, Px(12)),
        };
        // The rows scroll with a bar at the column's right edge, a small gap from the card, just where the
        // cards' own bar is above, so the two line up. Docked outermost first: bar, gap, card.
        _layersBar = new ModernScrollBar { Dock = DockStyle.Right, Visible = false };
        _layersPanel.Controls.Add(_layersCard);
        _layersPanel.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Px(4), BackColor = Theme.Surface });
        _layersPanel.Controls.Add(_layersBar);
        rows.Resize += (_, _) => LayoutLayerRows(rows);
        _layers.SizeChanged += (_, _) => LayoutLayerRows(rows);
        _layersBar.ValueChanged += (_, _) => _layers.Top = -_layersBar.Value;
        WheelScroll.Register(_layersPanel, delta => ScrollLayers(-delta / 120 * 3 * _layers.RowHeightPx));
        _layers.RowClicked += LayerRowClicked;
        _layers.EyeClicked += LayerEyeClicked;
        _layers.LockClicked += LayerLockClicked;
        _layers.ChevronClicked += LayerChevronClicked;
        _layers.RowMoved += LayerRowMoved;
        return _layersPanel;
    }

    private ModernScrollBar? _layersBar;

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
}
