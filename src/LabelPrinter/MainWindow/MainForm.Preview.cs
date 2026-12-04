using System.Drawing.Drawing2D;

namespace LabelPrinter;

/// <summary>
/// The label preview: the label on a canvas, drawn with the rounded corners and soft shadow of a real
/// die-cut label, with a floating bar at the bottom for zoom and for paging through a list's rows.
/// <para>
/// Zoom is either "fit" (the label fills the pane; the default) or a factor of the label's real size on
/// screen (100 % = as large as the label itself). A label larger than the pane can be scrolled.
/// </para>
/// </summary>
public sealed partial class MainForm
{
    /// <summary>Zoom steps, as factors of the label's real size.</summary>
    private static readonly float[] ZoomSteps = [0.5f, 0.75f, 1f, 1.5f, 2f, 3f, 4f, 6f];

    private readonly Panel _previewHost = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly PillPanel _previewBar = new();
    private readonly Label _previewRow = new() { AutoSize = true, TextAlign = ContentAlignment.MiddleCenter };
    private readonly ModernButton _zoomLabel = new() { Subtle = true };
    private ModernButton? _rowPrev, _rowNext, _zoomOut, _zoomIn;
    private Control? _rowDivider;

    /// <summary>The zoom as a factor of the real size, or null to fit the pane.</summary>
    private float? _zoom;

    /// <summary>The label as last drawn for the screen, kept while neither the label nor the scale changes.</summary>
    private Bitmap? _previewCache;
    private (float Scale, bool Dots, Bitmap? Label) _previewCacheKey;

    /// <summary>Builds the preview pane: the canvas with the label, and the floating bar over it.</summary>
    private void BuildPreview()
    {
        _previewHost.BackColor = Theme.Canvas;
        _preview.BackColor = Theme.Canvas;
        _preview.Dock = DockStyle.None;
        _previewHost.Controls.Add(_preview);
        _split.Panel2.BackColor = Theme.Canvas;
        _split.Panel2.Controls.Add(_previewHost);

        ModernButton Tool(IconGlyph glyph, string tip, Action click)
        {
            var b = new ModernButton { Image = _icons.Glyph(glyph), Subtle = true, Margin = Padding.Empty, AccessibleName = tip };
            new ToolTip().SetToolTip(b, tip);
            b.Click += (_, _) => click();
            return b;
        }
        _rowPrev = Tool(Icons.ChevronLeft, Strings.DataPrevTip, () => ShowDataRow(_dataRow - 1));
        _rowNext = Tool(Icons.ChevronRight, Strings.DataNextTip, () => ShowDataRow(_dataRow + 1));
        _previewRow.ForeColor = Theme.Text;
        _previewRow.BackColor = Theme.Card;
        _rowDivider = new Panel { Width = Math.Max(1, Px(1)), BackColor = Theme.Divider };
        _zoomOut = Tool(Icons.ZoomOut, Strings.ZoomOutTip, () => StepZoom(-1));
        _zoomIn = Tool(Icons.ZoomIn, Strings.ZoomInTip, () => StepZoom(+1));
        _zoomLabel.Margin = Padding.Empty;
        _zoomLabel.Click += (_, _) => SetZoom(_zoom is null ? 1f : null);
        new ToolTip().SetToolTip(_zoomLabel, Strings.ZoomToggleTip);
        _previewBar.Controls.AddRange([_rowPrev, _previewRow, _rowNext, _rowDivider, _zoomOut, _zoomLabel, _zoomIn]);
        _split.Panel2.Controls.Add(_previewBar);
        _previewBar.BringToFront();

        _previewHost.Resize += (_, _) => LayoutPreview();
        _split.Panel2.Resize += (_, _) => PlaceBar();
        _previewBar.SizeChanged += (_, _) => PlaceBar();
        // Ctrl + mouse wheel zooms, as in most programs; the wheel alone scrolls a large label.
        _preview.MouseWheel += (_, e) =>
        {
            if ((ModifierKeys & Keys.Control) == 0) return;
            StepZoom(e.Delta > 0 ? +1 : -1);
            ((HandledMouseEventArgs)e).Handled = true;
        };
        UpdatePreviewBar();
    }

    /// <summary>The menu items for zoom (View menu), with their shortcuts.</summary>
    private ToolStripItem[] ZoomMenuItems() =>
    [
        new ToolStripMenuItem(Strings.ZoomIn, _icons.Glyph(Icons.ZoomIn), (_, _) => StepZoom(+1))
            { ShortcutKeys = Keys.Control | Keys.Oemplus, ShortcutKeyDisplayString = "Ctrl++" },
        new ToolStripMenuItem(Strings.ZoomOut, _icons.Glyph(Icons.ZoomOut), (_, _) => StepZoom(-1))
            { ShortcutKeys = Keys.Control | Keys.OemMinus, ShortcutKeyDisplayString = "Ctrl+−" },
        new ToolStripMenuItem(Strings.ZoomFit, _icons.Glyph(Icons.ZoomFit), (_, _) => SetZoom(null))
            { ShortcutKeys = Keys.Control | Keys.D0 },
        new ToolStripMenuItem(Strings.ZoomActual, null, (_, _) => SetZoom(1f))
            { ShortcutKeys = Keys.Control | Keys.D1 },
    ];

    /// <summary>The bar sits centred near the bottom of the pane.</summary>
    private void PlaceBar()
    {
        var pane = _split.Panel2.ClientSize;
        _previewBar.Location = new Point((pane.Width - _previewBar.Width) / 2, pane.Height - _previewBar.Height - Px(14));
    }

    /// <summary>Room kept free at the bottom of the pane for the bar, so it never covers a fitted label.</summary>
    private int BarRoom => _previewBar.Height + Px(28);

    /// <summary>How many screen pixels one printer dot takes at 100 % (the label at its real size).</summary>
    private float RealScale => DeviceDpi / LabelRenderer.Dpi;

    /// <summary>The scale that fits the label in the pane.</summary>
    private float FitScale
    {
        get
        {
            if (_label is null) return 1;
            return PreviewGeometry.FitScale(_previewHost.ClientSize, _label.Size, Px(32), BarRoom);
        }
    }

    /// <summary>Screen pixels per printer dot at the current zoom.</summary>
    private float PreviewScale
    {
        get
        {
            float scale = _zoom is float z ? RealScale * z : FitScale;
            // "Show printer dots": a whole number of pixels per dot, so each dot is a sharp, even square.
            return _showDots.Checked && scale >= 1f ? MathF.Floor(scale) : scale;
        }
    }

    private void SetZoom(float? zoom)
    {
        _zoom = zoom is float z ? Math.Clamp(z, ZoomSteps[0], ZoomSteps[^1]) : null;
        LayoutPreview();
        UpdatePreviewBar();
    }

    /// <summary>To the next zoom step up or down from the current scale (also from "fit").</summary>
    private void StepZoom(int direction) => SetZoom(PreviewGeometry.NextZoom(ZoomSteps, PreviewScale / RealScale, direction));

    /// <summary>
    /// Sizes the canvas: the pane's size when the label fits, larger (so the pane scrolls) when zoomed in
    /// beyond it.
    /// </summary>
    private void LayoutPreview()
    {
        var client = _previewHost.ClientSize;
        if (_label is null || client.Width <= 0) return;
        float scale = PreviewScale;
        int margin = Px(32);
        int w = (int)(_label.Width * scale) + 2 * margin, h = (int)(_label.Height * scale) + margin + BarRoom;
        _preview.Size = new Size(Math.Max(client.Width, w), Math.Max(client.Height, h));
        _preview.Invalidate();
    }

    /// <summary>The bar shows the list row (with a list of several rows) and the zoom.</summary>
    private void UpdatePreviewBar()
    {
        if (_rowPrev is null) return;
        bool rows = _data is { Rows.Count: > 1 };
        Control[] order = [_rowPrev, _previewRow, _rowNext!, _rowDivider!, _zoomOut!, _zoomLabel, _zoomIn!];
        foreach (var c in order.Take(4)) c.Visible = rows;
        // Showing a control for the first time moves it in its parent's list, and the bar lays its controls
        // out in list order: put them back in order.
        for (int i = 0; i < order.Length; i++) _previewBar.Controls.SetChildIndex(order[i], i);
        if (_data is { Rows.Count: > 0 } d)
            _previewRow.Text = string.Format(Strings.DataRow, _dataRow + 1, d.Rows.Count);
        _zoomLabel.Text = _zoom is float z ? $"{z * 100:0} %" : Strings.ZoomFit;
        // The texts sit in the middle of the bar's height, beside the buttons.
        int buttonHeight = _zoomLabel.GetPreferredSize(Size.Empty).Height;
        _previewRow.Margin = new Padding(Px(4), (buttonHeight - _previewRow.PreferredHeight) / 2, Px(4), 0);
        _rowDivider!.Height = buttonHeight - Px(12);
        _rowDivider.Margin = new Padding(Px(6), Px(6), Px(6), 0);
        _zoomOut!.Enabled = _zoom is null || _zoom > ZoomSteps[0];
        _zoomIn!.Enabled = _zoom is null || _zoom < ZoomSteps[^1];
    }

    /// <summary>
    /// Where the label is on the canvas, in screen pixels: centred in the space above the bar (or at the
    /// margin when larger than the pane). Empty before the label is drawn.
    /// </summary>
    private Rectangle LabelOnScreen()
    {
        if (_label is null) return Rectangle.Empty;
        float scale = PreviewScale;
        int w = (int)(_label.Width * scale), h = (int)(_label.Height * scale);
        int margin = Px(32);
        int x = Math.Max(margin, (_preview.Width - w) / 2);
        int y = Math.Max(margin, (_preview.Height - BarRoom + margin - h) / 2);
        return new Rectangle(x, y, w, h);
    }

    /// <summary>Screen pixels per millimetre on the label at the current zoom.</summary>
    private float PixelsPerMm => PreviewScale * LabelRenderer.Dpi / 25.4f;

    private void PaintPreview(object? sender, PaintEventArgs e)
    {
        if (_label is null) return;
        var g = e.Graphics;
        float scale = PreviewScale;
        var onScreen = LabelOnScreen();
        int x = onScreen.X, y = onScreen.Y, w = onScreen.Width, h = onScreen.Height;
        if (w <= 0 || h <= 0) return;
        var rect = new RectangleF(x, y, w, h);
        // Die-cut labels have corners rounded by about 1 mm (8 printer dots).
        float radius = Math.Min(8 * scale, Math.Min(w, h) / 4f);

        DrawSoftShadow(g, rect, radius);
        var picture = PreviewPicture(scale, w, h);
        using var brush = new TextureBrush(picture) { WrapMode = WrapMode.Clamp };
        brush.TranslateTransform(x, y);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Theme.RoundedRect(rect, radius);
        g.FillPath(brush, path);
        // A hairline edge so the white label stands apart from a light canvas.
        using var edge = new Pen(Color.FromArgb(Theme.IsDark ? 0 : 30, 0, 0, 0));
        g.DrawPath(edge, path);
        PaintCanvasOverlay(g, onScreen);
    }

    /// <summary>
    /// The label drawn at the screen scale: smoothly (much like the printed label) or, with "show printer
    /// dots", each dot as a sharp square. Kept until the label or the scale changes.
    /// </summary>
    private Bitmap PreviewPicture(float scale, int w, int h)
    {
        bool dots = _showDots.Checked && scale >= 1f;
        if (_previewCache is not null && _previewCacheKey == (scale, dots, _label))
            return _previewCache;
        _previewCache?.Dispose();
        var picture = new Bitmap(w, h);
        using (var g = Graphics.FromImage(picture))
        {
            if (dots)
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(_label!, new Rectangle(0, 0, w, h));
            }
            else
            {
                using var smooth = LabelRenderer.Render(CurrentScene(out _), out _, LabelRenderer.Dpi * scale, forPrinter: false);
                g.DrawImage(smooth, new Rectangle(0, 0, w, h), new Rectangle(0, 0, smooth.Width, smooth.Height), GraphicsUnit.Pixel);
            }
        }
        _previewCacheKey = (scale, dots, _label);
        return _previewCache = picture;
    }

    /// <summary>A soft drop shadow: a few widening, fading rounded outlines, a little below the label.</summary>
    private void DrawSoftShadow(Graphics g, RectangleF rect, float radius)
    {
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int steps = Px(10);
        int strength = Theme.IsDark ? 22 : 12;
        for (int i = steps; i >= 1; i--)
        {
            var r = RectangleF.Inflate(rect, i, i);
            r.Offset(0, Px(3));
            using var path = Theme.RoundedRect(r, radius + i);
            using var brush = new SolidBrush(Color.FromArgb(Math.Max(1, strength * (steps - i + 1) / steps), 0, 0, 0));
            g.FillPath(brush, path);
        }
        g.SmoothingMode = smoothing;
    }
}
