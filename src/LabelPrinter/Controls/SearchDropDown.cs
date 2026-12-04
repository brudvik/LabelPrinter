using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace LabelPrinter;

/// <summary>
/// A drop-down list drawn in the app's own colours, light or dark (ComboBox's list is not), with a search
/// box at the top when the list is long. Can show a sample of each item, e.g. a font in its own typeface.
/// Keyboard: arrows change the choice; Alt+Down, F4, Enter or Space opens the list; typing opens it
/// and searches (short lists jump to the first item starting with that letter).
/// </summary>
public sealed class SearchDropDown : Control
{
    private int _selected = -1;
    private bool _hover;
    private ToolStripDropDown? _popup;
    private long _closedAt;
    private readonly Dictionary<object, Font?> _sampleFonts = [];

    public SearchDropDown()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        TabStop = true;
    }

    /// <summary>The choices. Fill before showing; any object, shown through <see cref="ItemText"/>.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public List<object> Items { get; } = [];

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<object, string> ItemText { get; set; } = o => o.ToString() ?? "";

    /// <summary>If set, each item shows <see cref="SampleText"/> in the font this returns (null = no sample).</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<object, Font?>? SampleFont { get; set; }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string SampleText { get; set; } = "AaBb Æøå";

    /// <summary>Lists with at least this many items get a search box.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SearchFrom { get; set; } = 8;

    /// <summary>Width of the open list at 100 % scaling; it is never narrower than the control.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int DropDownWidth { get; set; }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int MaxVisibleItems { get; set; } = 14;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selected;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, -1);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value, Items.Count);
            if (value == _selected) return;
            _selected = value;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>The chosen item. Setting an item that is not in the list changes nothing.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? SelectedItem
    {
        get => _selected >= 0 && _selected < Items.Count ? Items[_selected] : null;
        set
        {
            int i = value is null ? -1 : Items.IndexOf(value);
            if (i >= 0 || value is null) SelectedIndex = i;
        }
    }

    public event EventHandler? SelectedIndexChanged;

    public bool DroppedDown => _popup is { Visible: true };

    protected override Size DefaultSize => new(150, 23);

    // ---------- the closed control ----------

    protected override void OnPaint(PaintEventArgs e)
    {
        // Windows 11 style: a rounded field, a shade lighter under the mouse, and an accent line along the
        // bottom while it has focus or its list is open.
        var g = e.Graphics;
        var r = ClientRectangle;
        using (var parentBack = new SolidBrush(Parent?.BackColor ?? Theme.Surface))
            g.FillRectangle(parentBack, r); // the corners outside the rounding
        bool focused = Enabled && (Focused || DroppedDown);
        Color fore = Enabled ? Theme.Text : Theme.TextDisabled;
        float radius = LogicalToDeviceUnits(4);
        var box = new RectangleF(0, 0, r.Width, r.Height);

        Theme.FillRounded(g, Enabled && _hover && !focused ? Blend(Theme.Input, Theme.Text, 0.04f) : Theme.Input, box, radius);
        Theme.DrawRounded(g, Theme.Border, box, radius);
        if (focused)
        {
            // The accent line, inside the rounding.
            int line = Math.Max(2, LogicalToDeviceUnits(2));
            var clip = g.Clip;
            using var path = Theme.RoundedRect(box, radius);
            g.SetClip(path);
            using var accent = new SolidBrush(Theme.Accent);
            g.FillRectangle(accent, 0, r.Height - line, r.Width, line);
            g.Clip = clip;
        }

        int arrow = LogicalToDeviceUnits(24);
        var textArea = new Rectangle(LogicalToDeviceUnits(8), 0, r.Width - arrow - LogicalToDeviceUnits(8), r.Height);
        TextRenderer.DrawText(g, SelectedItem is { } item ? ItemText(item) : "", Font, textArea, fore, TextFlags);
        DrawChevron(g, new Rectangle(r.Width - arrow, 0, arrow, r.Height), Enabled ? Theme.TextSecondary : Theme.TextDisabled);
    }

    private static Color Blend(Color a, Color b, float amount) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * amount), (int)(a.G + (b.G - a.G) * amount), (int)(a.B + (b.B - a.B) * amount));

    /// <summary>The height that fits the font with room around it (at least the usual 28 px at 100 %).</summary>
    public int FittingHeight => Math.Max(LogicalToDeviceUnits(28), Font.Height + LogicalToDeviceUnits(10));

    private const TextFormatFlags TextFlags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left
        | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

    private void DrawChevron(Graphics g, Rectangle area, Color color)
    {
        float half = LogicalToDeviceUnits(4);
        float cx = area.X + area.Width / 2f, cy = area.Y + area.Height / 2f;
        using var pen = new Pen(color, Math.Max(1f, LogicalToDeviceUnits(10) / 10f));
        var mode = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.DrawLines(pen, [new PointF(cx - half, cy - half / 2), new PointF(cx, cy + half / 2), new PointF(cx + half, cy - half / 2)]);
        g.SmoothingMode = mode;
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        // A click on the control while the list is open closes the list first; don't reopen it at once.
        if (Environment.TickCount64 - _closedAt > 200) OpenList(null);
    }

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown
        || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || Items.Count == 0) return;
        int? to = null;
        switch (e.KeyCode)
        {
            case Keys.Down when e.Alt:
            case Keys.F4:
            case Keys.Enter:
            case Keys.Space:
                OpenList(null);
                break;
            case Keys.Down: to = _selected + 1; break;
            case Keys.Up: to = _selected - 1; break;
            case Keys.Home: to = 0; break;
            case Keys.End: to = Items.Count - 1; break;
            default: return;
        }
        if (to is int i) SelectedIndex = Math.Clamp(i, 0, Items.Count - 1);
        e.Handled = e.SuppressKeyPress = true;
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (e.Handled || char.IsControl(e.KeyChar) || Items.Count == 0) return;
        e.Handled = true;
        if (Items.Count >= SearchFrom)
        {
            OpenList(e.KeyChar.ToString());
            return;
        }
        for (int step = 1; step <= Items.Count; step++)
        {
            int i = (_selected + step + Items.Count) % Items.Count;
            if (ItemText(Items[i]).StartsWith(e.KeyChar.ToString(), StringComparison.CurrentCultureIgnoreCase))
            {
                SelectedIndex = i;
                return;
            }
        }
    }

    // ---------- the open list ----------

    /// <summary>Marks the "no matches" line in the list; real entries are item indexes.</summary>
    private static readonly object NoMatch = new();

    private void OpenList(string? search)
    {
        if (Items.Count == 0 || DroppedDown || !Enabled) return;

        bool withSearch = Items.Count >= SearchFrom;
        int rowHeight = Math.Max(LogicalToDeviceUnits(SampleFont is null ? 28 : 32), Font.Height + LogicalToDeviceUnits(10));
        int width = Math.Max(Width, LogicalToDeviceUnits(DropDownWidth));
        int pad = LogicalToDeviceUnits(6);

        var panel = new Panel { BackColor = Theme.Flyout, Padding = new Padding(LogicalToDeviceUnits(4)) };
        var list = new ListBox
        {
            DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = rowHeight, BorderStyle = BorderStyle.None,
            IntegralHeight = false, Dock = DockStyle.Fill, Font = Font, BackColor = Theme.Flyout,
        };
        panel.Controls.Add(list);

        TextBox? box = null;
        int searchHeight = 0;
        if (withSearch)
        {
            box = new TextBox { Dock = DockStyle.Fill, Font = Font, PlaceholderText = Strings.SearchPlaceholder };
            var holder = new Panel { Dock = DockStyle.Top, Padding = new Padding(pad), BackColor = Theme.Flyout };
            searchHeight = box.PreferredHeight + 2 * pad;
            holder.Height = searchHeight;
            holder.Controls.Add(box);
            panel.Controls.Add(holder);
        }
        panel.Size = new Size(width, Math.Min(Items.Count, MaxVisibleItems) * rowHeight + searchHeight + 2);

        // Which items match the search: those starting with it first, then those containing it.
        var shown = new List<int>();
        void Filter()
        {
            string q = box?.Text.Trim() ?? "";
            shown.Clear();
            if (q.Length == 0)
            {
                shown.AddRange(Enumerable.Range(0, Items.Count));
            }
            else
            {
                var starts = new List<int>();
                var contains = new List<int>();
                for (int i = 0; i < Items.Count; i++)
                {
                    string t = ItemText(Items[i]);
                    if (t.StartsWith(q, StringComparison.CurrentCultureIgnoreCase)) starts.Add(i);
                    else if (t.Contains(q, StringComparison.CurrentCultureIgnoreCase)) contains.Add(i);
                }
                shown.AddRange(starts);
                shown.AddRange(contains);
            }
            list.BeginUpdate();
            list.Items.Clear();
            if (shown.Count == 0) list.Items.Add(NoMatch);
            foreach (int i in shown) list.Items.Add(i);
            list.EndUpdate();
            if (shown.Count > 0)
                list.SelectedIndex = q.Length > 0 ? 0 : Math.Max(0, shown.IndexOf(_selected));
        }

        void Move(int by)
        {
            if (shown.Count == 0) return;
            list.SelectedIndex = Math.Clamp(list.SelectedIndex + by, 0, shown.Count - 1);
        }

        var popup = new ToolStripDropDown { Padding = Padding.Empty, AutoClose = true, DropShadowEnabled = true };
        void Choose()
        {
            if (list.SelectedItem is not int i) return;
            popup.Close(ToolStripDropDownCloseReason.ItemClicked);
            SelectedIndex = i;
            Focus();
        }

        var boldFont = new Font(Font, FontStyle.Bold); // the current choice; disposed when the list closes
        list.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            var g = e.Graphics;
            object entry = list.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0 && entry is int;
            // Windows 11 list style: a rounded highlight under the pointer, and a short accent bar at the left
            // of the current choice.
            using (var back = new SolidBrush(Theme.Flyout))
                g.FillRectangle(back, e.Bounds);
            var row = RectangleF.Inflate(e.Bounds, 0, -LogicalToDeviceUnits(2));
            float radius = LogicalToDeviceUnits(4);
            if (selected) Theme.FillRounded(g, Theme.Hover, row, radius);
            if (entry is int current && current == _selected)
            {
                float barH = row.Height * 0.45f, barW = Math.Max(3, LogicalToDeviceUnits(3));
                Theme.FillRounded(g, Theme.Accent, new RectangleF(row.X, row.Y + (row.Height - barH) / 2, barW, barH), barW / 2);
            }
            var area = Rectangle.Inflate(e.Bounds, -pad - LogicalToDeviceUnits(4), 0);
            if (entry is not int index)
            {
                TextRenderer.DrawText(g, Strings.SearchNoMatch, Font, area, Theme.TextSecondary, TextFlags);
                return;
            }
            Color fore = Theme.Text;
            object item = Items[index];
            var nameArea = SampleFont is null ? area : area with { Width = area.Width * 55 / 100 };
            TextRenderer.DrawText(g, ItemText(item), index == _selected ? boldFont : Font, nameArea, fore, TextFlags);
            if (SampleOf(item) is Font sample)
            {
                var sampleArea = area with { X = nameArea.Right, Width = area.Right - nameArea.Right };
                TextRenderer.DrawText(g, SampleText, sample, sampleArea, Theme.TextSecondary,
                    TextFlags & ~TextFormatFlags.Left | TextFormatFlags.Right);
            }
        };
        list.MouseMove += (_, e) =>
        {
            int i = list.IndexFromPoint(e.Location);
            if (i >= 0 && i != list.SelectedIndex && list.Items[i] is int) list.SelectedIndex = i;
        };
        list.MouseClick += (_, _) => Choose();

        void Keys_(object? sender, KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Down: Move(1); break;
                case Keys.Up: Move(-1); break;
                case Keys.PageDown: Move(MaxVisibleItems - 1); break;
                case Keys.PageUp: Move(-(MaxVisibleItems - 1)); break;
                case Keys.Enter: Choose(); break;
                case Keys.Escape: popup.Close(ToolStripDropDownCloseReason.Keyboard); Focus(); break;
                default: return;
            }
            e.Handled = e.SuppressKeyPress = true;
        }
        list.KeyDown += Keys_;
        if (box is not null)
        {
            box.KeyDown += Keys_;
            box.TextChanged += (_, _) => Filter();
        }

        var host = new ToolStripControlHost(panel) { AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty, Size = panel.Size };
        popup.Items.Add(host);
        popup.Closed += (_, _) =>
        {
            _closedAt = Environment.TickCount64;
            _popup = null;
            Invalidate();
            BeginInvoke(() => { popup.Dispose(); boldFont.Dispose(); });
        };

        Filter();
        _popup = popup;
        popup.Show(this, new Point(0, Height));
        Invalidate();
        if (box is not null)
        {
            box.Focus();
            box.Text = search ?? "";
            box.SelectionStart = box.TextLength;
        }
        else
        {
            list.Focus();
        }
    }

    /// <summary>The font for an item's sample, made once and kept (null if there is none).</summary>
    private Font? SampleOf(object item)
    {
        if (SampleFont is null) return null;
        if (!_sampleFonts.TryGetValue(item, out var font))
        {
            try { font = SampleFont(item); }
            catch (ArgumentException) { font = null; } // e.g. a font family without a regular style
            _sampleFonts[item] = font;
        }
        return font;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _popup?.Dispose();
            foreach (var f in _sampleFonts.Values) f?.Dispose();
            _sampleFonts.Clear();
        }
        base.Dispose(disposing);
    }
}

/// <summary>A <see cref="SearchDropDown"/> on a toolbar.</summary>
public sealed class ToolStripSearchDropDown : ToolStripControlHost
{
    private static readonly ToolTip Tips = new();

    private readonly int _logicalWidth;

    /// <param name="width">Width at 100 % scaling; <see cref="Fit"/> scales it for the window.</param>
    public ToolStripSearchDropDown(int width, string toolTip) : base(new SearchDropDown())
    {
        _logicalWidth = width;
        AutoSize = false;
        Size = new Size(width, 28);
        Tips.SetToolTip(Control, toolTip);
    }

    /// <summary>
    /// Sizes the field for the window's font and scaling: the width grows with display scaling and
    /// <paramref name="textScale"/> (Windows' text size), the height fits the font.
    /// </summary>
    public void Fit(Font font, float dpiScale, float textScale)
    {
        Control.Font = font;
        Size = new Size((int)Math.Round(_logicalWidth * dpiScale * textScale), DropDown.FittingHeight);
    }

    public SearchDropDown DropDown => (SearchDropDown)Control;
    public List<object> Items => DropDown.Items;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => DropDown.SelectedIndex;
        set => DropDown.SelectedIndex = value;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public object? SelectedItem
    {
        get => DropDown.SelectedItem;
        set => DropDown.SelectedItem = value;
    }

    public event EventHandler? SelectedIndexChanged
    {
        add => DropDown.SelectedIndexChanged += value;
        remove => DropDown.SelectedIndexChanged -= value;
    }
}
