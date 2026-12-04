namespace LabelPrinter;

/// <summary>
/// A rounded card with a header (icon, title, and a short summary) and a body below it, as the sections of
/// the text column. A collapsible card folds away to its header when not in use; the summary then says what
/// it holds ("QR code · https://…", "None"), and a click on the header (or Space/Enter on it) opens it.
/// <para>
/// The card is a one-column table: row 0 is the header, row 1 the <see cref="Body"/>. It sizes itself to its
/// content (<see cref="TableLayoutPanel.AutoSize"/>) unless it fills its parent, as the text card does.
/// </para>
/// </summary>
public sealed class Card : TableLayoutPanel
{
    private readonly CardHeader _header;
    private bool _expanded = true;

    /// <summary>Where the card's content goes: a one-column table that grows with what is put in it.</summary>
    public TableLayoutPanel Body { get; }

    /// <summary>Raised when the user opens or closes the card.</summary>
    public event EventHandler? ExpandedChanged;

    /// <param name="fill">The card fills its parent (its body takes the free height) instead of fitting its content.</param>
    public Card(string title, IconGlyph icon, Icons icons, bool collapsible, bool fill = false)
    {
        DoubleBuffered = true;
        ColumnCount = 1;
        RowCount = 2;
        BackColor = Theme.Card;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        RowStyles.Add(fill ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
        if (!fill)
        {
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
        }

        _header = new CardHeader(title, icons.Glyph(icon, Theme.TextSecondary), collapsible)
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty,
        };
        _header.Toggle += (_, _) => SetExpanded(!_expanded, byUser: true);
        Body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, Margin = Padding.Empty, Padding = Padding.Empty,
            AutoSize = !fill, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Theme.Card,
        };
        Body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        if (fill) Body.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // the one control fills the body
        Controls.Add(_header, 0, 0);
        Controls.Add(Body, 0, 1);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyPadding();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        ApplyPadding();
    }

    /// <summary>Room inside the rounded border; less at the bottom when closed (only the header shows).</summary>
    private void ApplyPadding()
    {
        int side = LogicalToDeviceUnits(12);
        Padding = new Padding(side, LogicalToDeviceUnits(4), side, _expanded ? LogicalToDeviceUnits(12) : LogicalToDeviceUnits(4));
    }

    /// <summary>Whether the body shows. Setting it does not count as the user's choice.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Expanded
    {
        get => _expanded;
        set => SetExpanded(value, byUser: false);
    }

    /// <summary>What the card holds, shown in the header while the card is closed.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string? Summary
    {
        get => _header.Summary;
        set => _header.Summary = value;
    }

    /// <summary>
    /// A short note shown after the title whether the card is open or closed, such as which of several
    /// texts it edits ("2 of 3"); null for none.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string? Badge
    {
        get => _header.Badge;
        set => _header.Badge = value;
    }

    private void SetExpanded(bool value, bool byUser)
    {
        if (_expanded == value) return;
        _expanded = value;
        _header.Expanded = value;
        SuspendLayout();
        Body.Visible = value;
        ApplyPadding();
        ResumeLayout(true);
        Invalidate();
        if (byUser) ExpandedChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // The parent's colour in the corners, then the rounded card with a hairline border.
        using (var back = new SolidBrush(Parent?.BackColor ?? Theme.Surface))
            e.Graphics.FillRectangle(back, ClientRectangle);
        var r = new RectangleF(0, 0, Width, Height);
        float radius = LogicalToDeviceUnits(8);
        Theme.FillRounded(e.Graphics, Theme.Card, r, radius);
        Theme.DrawRounded(e.Graphics, Theme.Border, r, radius);
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        Invalidate(); // the rounded border is drawn for the whole size
    }

    /// <summary>
    /// The card's header: icon, title in semibold, the summary in the quieter colour (while closed), and a
    /// chevron when the card can be closed. Takes keyboard focus like a button and shows a focus outline.
    /// </summary>
    private sealed class CardHeader : Control
    {
        private readonly Image _icon;
        private readonly bool _collapsible;
        private readonly Font _titleFont;
        private string? _summary;
        private string? _badge;
        private bool _expanded = true;
        private bool _hover;

        public event EventHandler? Toggle;

        public CardHeader(string title, Image icon, bool collapsible)
        {
            Text = title;
            _icon = icon;
            _collapsible = collapsible;
            _titleFont = Theme.HeadingFont(10f);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Selectable, collapsible);
            TabStop = collapsible;
            BackColor = Theme.Card;
            Cursor = collapsible ? Cursors.Hand : Cursors.Default;
            AccessibleRole = collapsible ? AccessibleRole.PushButton : AccessibleRole.StaticText;
            AccessibleName = title;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string? Summary
        {
            get => _summary;
            set { _summary = value; Invalidate(); UpdateAccessibleDescription(); }
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string? Badge
        {
            get => _badge;
            set { if (_badge == value) return; _badge = value; Invalidate(); }
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Expanded
        {
            get => _expanded;
            set { _expanded = value; Invalidate(); UpdateAccessibleDescription(); }
        }

        /// <summary>Screen readers hear whether the section is open, and what it holds when closed.</summary>
        private void UpdateAccessibleDescription() =>
            AccessibleDescription = _collapsible ? (_expanded ? Strings.CardExpanded : $"{Strings.CardCollapsed}: {_summary}") : null;

        public override Size GetPreferredSize(Size proposedSize) =>
            new(proposedSize.Width, Math.Max(LogicalToDeviceUnits(36), _titleFont.Height + LogicalToDeviceUnits(14)));

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            Height = GetPreferredSize(Size).Height;
        }

        protected override void OnCreateControl()
        {
            base.OnCreateControl();
            Height = GetPreferredSize(Size).Height;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int gap = LogicalToDeviceUnits(8);
            int iconY = (Height - _icon.Height) / 2;
            g.DrawImage(_icon, 0, iconY, _icon.Width, _icon.Height);

            int x = _icon.Width + gap;
            int chevron = _collapsible ? LogicalToDeviceUnits(20) : 0;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix
                | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            // Measured without the ellipsis flag: with it and no size given, the measure comes out too narrow.
            var titleSize = TextRenderer.MeasureText(g, Text, _titleFont, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            var titleArea = new Rectangle(x, 0, Math.Min(titleSize.Width, Width - x - chevron), Height);
            TextRenderer.DrawText(g, Text, _titleFont, titleArea, Theme.Text, flags);

            int after = titleArea.Right;
            if (!string.IsNullOrEmpty(_badge))
            {
                var badgeSize = TextRenderer.MeasureText(g, _badge, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                var badgeArea = new Rectangle(after + gap, 0, Math.Max(0, Math.Min(badgeSize.Width, Width - after - gap - chevron)), Height);
                TextRenderer.DrawText(g, _badge, Font, badgeArea, Theme.Accent, flags);
                after = badgeArea.Right;
            }

            // While closed, what the card holds, after the title.
            if (!_expanded && !string.IsNullOrEmpty(_summary))
            {
                int sx = after + gap;
                var summaryArea = new Rectangle(sx, 0, Math.Max(0, Width - sx - chevron - gap / 2), Height);
                TextRenderer.DrawText(g, _summary, Font, summaryArea, Theme.TextSecondary, flags);
            }

            if (_collapsible)
                DrawChevron(g, new Rectangle(Width - chevron, 0, chevron, Height), _hover ? Theme.Text : Theme.TextSecondary);

            if (Focused && ShowFocusCues)
            {
                // Keyboard focus: an outline in the text colour, as Windows 11 draws it.
                var ring = new RectangleF(-LogicalToDeviceUnits(4), LogicalToDeviceUnits(2),
                    Width + LogicalToDeviceUnits(8), Height - LogicalToDeviceUnits(4));
                Theme.DrawRounded(g, Theme.Text, ring, LogicalToDeviceUnits(4), Math.Max(2, LogicalToDeviceUnits(2)));
            }
        }

        /// <summary>A thin chevron: down when the card is closed (it opens downwards), up when open.</summary>
        private void DrawChevron(Graphics g, Rectangle area, Color color)
        {
            float half = LogicalToDeviceUnits(4);
            float cx = area.X + area.Width / 2f, cy = area.Y + area.Height / 2f;
            float dir = _expanded ? -1 : 1;
            using var pen = new Pen(color, Math.Max(1.2f, LogicalToDeviceUnits(12) / 10f))
            {
                StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round,
            };
            var mode = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.DrawLines(pen, [new PointF(cx - half, cy - dir * half / 2), new PointF(cx, cy + dir * half / 2), new PointF(cx + half, cy - dir * half / 2)]);
            g.SmoothingMode = mode;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (_collapsible && e.Button == MouseButtons.Left) Toggle?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_collapsible && e.KeyCode is Keys.Space or Keys.Enter)
            {
                Toggle?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _icon.Dispose();
                _titleFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
