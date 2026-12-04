namespace LabelPrinter;

/// <summary>
/// The open list of a <see cref="SearchDropDown"/>: a pop-up under the field with the items (drawn in the app's
/// colours, with a sample of each where one is given), and a search box at the top of long lists that
/// narrows the items as you type.
/// </summary>
public sealed partial class SearchDropDown
{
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
            box = new TextBox { Font = Font, PlaceholderText = Strings.SearchPlaceholder };
            // In the app's field frame, as every other text field: a plain text box has Windows' own border,
            // which shows as a white line in the dark theme.
            var field = new FieldFrame(box) { Dock = DockStyle.Fill };
            var holder = new Panel { Dock = DockStyle.Top, Padding = new Padding(pad), BackColor = Theme.Flyout };
            // The frame's height: the text, its padding (6 + 7 logical pixels, see FieldFrame) and the gap round it.
            searchHeight = box.PreferredHeight + LogicalToDeviceUnits(13) + 2 * pad;
            holder.Height = searchHeight;
            holder.Controls.Add(field);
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

    /// <summary>Opens the list as a click would, and returns it (for drawing it to a file in a snapshot run).</summary>
    internal ToolStripDropDown? OpenForSnapshot()
    {
        OpenList(null);
        return _popup;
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
}
