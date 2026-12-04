namespace LabelPrinter;

/// <summary>
/// Picks a motif for the label (from the picture card): every motif as a tile with its name, in a grid that
/// wraps to the dialog's width and scrolls. Click or Tab and arrows choose, a double-click or Enter uses it.
/// The motifs' source and licence are named at the bottom.
/// </summary>
public sealed class MotifDialog : AppDialog
{
    private readonly FlowLayoutPanel _tiles;
    private MotifTile? _chosen;

    /// <summary>The chosen motif's key, once the dialog closed with OK.</summary>
    public string? ChosenKey => _chosen?.Motif.Key;

    public MotifDialog() : base(Strings.MotifTitle)
    {
        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Margin = Padding.Empty };
        var motifs = Motifs.All();
        // Every tile as wide as the longest name in the app's language; the grid exactly six tiles wide.
        int longest = motifs.Max(m => TextRenderer.MeasureText(m.Name, Font).Width);
        var tileSize = new Size(Math.Max(S(96), longest + S(12)), S(90) + Font.Height);
        int cell = tileSize.Width + 2 * S(4);
        _tiles = new FlowLayoutPanel
        {
            AutoScroll = true, WrapContents = true, BackColor = Theme.Canvas, Margin = Padding.Empty,
            Padding = new Padding(S(8)),
            Size = new Size(6 * cell + 2 * S(8) + SystemInformation.VerticalScrollBarWidth, 3 * (tileSize.Height + 2 * S(4)) + 2 * S(8)),
        };
        foreach (var motif in motifs)
        {
            var tile = new MotifTile(motif) { Size = tileSize, Margin = new Padding(S(4)) };
            tile.Click += (_, _) => Choose(tile);
            tile.GotFocus += (_, _) => Choose(tile);
            tile.DoubleClick += (_, _) => { Choose(tile); DialogResult = DialogResult.OK; Close(); };
            _tiles.Controls.Add(tile);
        }
        layout.Controls.Add(_tiles);
        layout.Controls.Add(new Label
        {
            Text = Strings.MotifCredit, AutoSize = true, ForeColor = Theme.TextSecondary, Margin = new Padding(0, S(10), 0, 0),
        });
        SetContent(layout);
        AddButton(Strings.MotifUse, DialogResult.OK);
        AddButton(Strings.Cancel, DialogResult.Cancel);
        Choose((MotifTile)_tiles.Controls[0]);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ActiveControl = _chosen;
    }

    private void Choose(MotifTile tile)
    {
        if (_chosen == tile) return;
        if (_chosen is not null) _chosen.Chosen = false;
        _chosen = tile;
        tile.Chosen = true;
        _tiles.ScrollControlIntoView(tile);
    }

    /// <summary>Arrow keys move between tiles, as in a grid.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_chosen is not null && _chosen.Focused && keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down)
        {
            int perRow = Math.Max(1, _tiles.ClientSize.Width / (_chosen.Width + _chosen.Margin.Horizontal));
            int index = _tiles.Controls.IndexOf(_chosen) + keyData switch
            {
                Keys.Left => -1, Keys.Right => 1, Keys.Up => -perRow, _ => perRow,
            };
            if (index >= 0 && index < _tiles.Controls.Count) _tiles.Controls[index].Focus();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>One motif: the drawing on a small white label, and its name under it.</summary>
    private sealed class MotifTile : Control
    {
        private readonly Bitmap? _image;
        private bool _chosen, _hover;

        public Motif Motif { get; }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Chosen { get => _chosen; set { _chosen = value; Invalidate(); } }

        public MotifTile(Motif motif)
        {
            Motif = motif;
            _image = Motifs.Image(motif.Key);
            AccessibleName = motif.Name;
            AccessibleRole = AccessibleRole.ListItem;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            BackColor = Theme.Canvas;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new RectangleF(0, 0, Width, Height);
            if (_chosen || _hover) Theme.FillRounded(g, _chosen ? Theme.Checked : Theme.Hover, r, LogicalToDeviceUnits(6));
            if (_chosen)
                Theme.DrawRounded(g, Focused ? Theme.Accent : Theme.Border, r, LogicalToDeviceUnits(6), Math.Max(2, LogicalToDeviceUnits(2)));

            // The motif on a white card: as it will look on the label.
            int card = LogicalToDeviceUnits(64);
            var area = new Rectangle((Width - card) / 2, LogicalToDeviceUnits(8), card, card);
            Theme.FillRounded(g, Color.White, area, LogicalToDeviceUnits(4));
            if (_image is not null)
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(_image, Rectangle.Inflate(area, -LogicalToDeviceUnits(6), -LogicalToDeviceUnits(6)));
            }
            var text = new Rectangle(2, area.Bottom + LogicalToDeviceUnits(4), Width - 4, Font.Height + 2);
            TextRenderer.DrawText(g, Motif.Name, Font, text, Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _image?.Dispose();
            base.Dispose(disposing);
        }
    }
}
