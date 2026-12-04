using System.Drawing.Drawing2D;

namespace LabelPrinter;

/// <summary>
/// Choosing the part of a picture to keep: a frame over the picture, moved by dragging inside it and sized
/// by its edges and corners (a drag outside it draws a new one); what is cut away is dimmed. A button sets
/// the frame round what is in the picture, leaving out its empty margins.
/// </summary>
public sealed class CropDialog : AppDialog
{
    /// <summary>The part to keep, in the picture's pixels.</summary>
    public Rectangle Area => Rectangle.Round(_view.Area);

    private readonly CropView _view;

    /// <summary>A dialog over <paramref name="picture"/>, which it draws while open: give it an image no other thread uses.</summary>
    public CropDialog(Image picture) : base(Strings.CropTitle)
    {
        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Margin = Padding.Empty };
        layout.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(S(480), 0), Margin = new Padding(0, 0, 0, S(8)), Text = Strings.CropIntro,
        });
        _view = new CropView(picture) { Size = new Size(S(480), S(340)), Margin = Padding.Empty };
        layout.Controls.Add(_view);
        var trim = new ModernButton { Text = Strings.CropTrim, AutoSize = true, Margin = new Padding(0, S(8), 0, 0) };
        trim.Click += (_, _) => _view.Area = PictureEdits.Content(picture);
        layout.Controls.Add(trim);
        SetContent(layout);
        AddButton(Strings.CropApply, DialogResult.OK);
        AddButton(Strings.Cancel, DialogResult.Cancel);
    }

    /// <summary>The picture fitted in the control, and the frame over it.</summary>
    private sealed class CropView : Control
    {
        private readonly Image _picture;
        private RectangleF _area;       // picture pixels
        private Grip _grip = Grip.None; // what the pointer holds
        private PointF _from;           // where the drag started, picture pixels
        private RectangleF _start;      // the frame when it started

        public CropView(Image picture)
        {
            _picture = picture;
            _area = new RectangleF(Point.Empty, picture.Size);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Canvas;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public RectangleF Area
        {
            get => _area;
            set { _area = RectangleF.Intersect(value, new RectangleF(Point.Empty, _picture.Size)); Invalidate(); }
        }

        /// <summary>Where the picture is drawn, fitted and centred, and how many control pixels one picture pixel is.</summary>
        private (RectangleF Shown, float Scale) Fit()
        {
            float pad = LogicalToDeviceUnits(10);
            float scale = Math.Min((Width - 2 * pad) / _picture.Width, (Height - 2 * pad) / _picture.Height);
            var size = new SizeF(_picture.Width * scale, _picture.Height * scale);
            return (new RectangleF((Width - size.Width) / 2, (Height - size.Height) / 2, size.Width, size.Height), scale);
        }

        private RectangleF ToScreen(RectangleF r)
        {
            var (shown, k) = Fit();
            return new RectangleF(shown.X + r.X * k, shown.Y + r.Y * k, r.Width * k, r.Height * k);
        }

        private PointF ToPicture(Point p)
        {
            var (shown, k) = Fit();
            return new PointF((p.X - shown.X) / k, (p.Y - shown.Y) / k);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            _grip = GripAt(e.Location);
            _from = ToPicture(e.Location);
            if (_grip == Grip.None)
            {
                // A new frame, drawn from here.
                _area = new RectangleF(Clamp(_from), SizeF.Empty);
                _grip = Grip.SE;
            }
            _start = _area;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!Capture || _grip == Grip.None)
            {
                Cursor = GripAt(e.Location) switch
                {
                    Grip.Body => Cursors.SizeAll,
                    Grip.N or Grip.S => Cursors.SizeNS,
                    Grip.E or Grip.W => Cursors.SizeWE,
                    Grip.NW or Grip.SE => Cursors.SizeNWSE,
                    Grip.NE or Grip.SW => Cursors.SizeNESW,
                    _ => Cursors.Cross,
                };
                return;
            }
            var p = ToPicture(e.Location);
            float dx = p.X - _from.X, dy = p.Y - _from.Y;
            var bounds = new RectangleF(Point.Empty, _picture.Size);
            if (_grip == Grip.Body)
            {
                float x = Math.Clamp(_start.X + dx, 0, bounds.Width - _start.Width);
                float y = Math.Clamp(_start.Y + dy, 0, bounds.Height - _start.Height);
                _area = new RectangleF(x, y, _start.Width, _start.Height);
            }
            else
            {
                float l = _start.Left, t = _start.Top, r = _start.Right, b = _start.Bottom;
                if (_grip is Grip.W or Grip.NW or Grip.SW) l += dx;
                if (_grip is Grip.E or Grip.NE or Grip.SE) r += dx;
                if (_grip is Grip.N or Grip.NW or Grip.NE) t += dy;
                if (_grip is Grip.S or Grip.SW or Grip.SE) b += dy;
                // Dragged past the other side, the frame turns over rather than vanishing.
                _area = RectangleF.Intersect(RectangleF.FromLTRB(Math.Min(l, r), Math.Min(t, b), Math.Max(l, r), Math.Max(t, b)), bounds);
            }
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Capture = false;
            _grip = Grip.None;
            if (_area.Width < 2 || _area.Height < 2) _area = new RectangleF(Point.Empty, _picture.Size); // a click: the whole picture again
            Invalidate();
        }

        private PointF Clamp(PointF p) => new(Math.Clamp(p.X, 0, _picture.Width), Math.Clamp(p.Y, 0, _picture.Height));

        /// <summary>The frame's edge or corner under the pointer, inside it (Body), or None.</summary>
        private Grip GripAt(Point at)
        {
            var r = ToScreen(_area);
            float reach = LogicalToDeviceUnits(7);
            bool near(float a, float b) => Math.Abs(a - b) <= reach;
            bool inX = at.X >= r.Left - reach && at.X <= r.Right + reach, inY = at.Y >= r.Top - reach && at.Y <= r.Bottom + reach;
            if (!inX || !inY) return Grip.None;
            bool w = near(at.X, r.Left), e = near(at.X, r.Right), n = near(at.Y, r.Top), s = near(at.Y, r.Bottom);
            return (n, s, w, e) switch
            {
                (true, _, true, _) => Grip.NW, (true, _, _, true) => Grip.NE,
                (_, true, true, _) => Grip.SW, (_, true, _, true) => Grip.SE,
                (true, _, _, _) => Grip.N, (_, true, _, _) => Grip.S,
                (_, _, true, _) => Grip.W, (_, _, _, true) => Grip.E,
                _ => r.Contains(at) ? Grip.Body : Grip.None,
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            var (shown, _) = Fit();
            // On white, as on the label: a transparent picture shows what will print.
            g.FillRectangle(Brushes.White, shown);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(_picture, shown);
            var frame = ToScreen(_area);
            using (var dim = new Region(shown))
            {
                dim.Exclude(frame);
                using var shade = new SolidBrush(Color.FromArgb(140, 0, 0, 0));
                g.FillRegion(shade, dim);
            }
            using var pen = new Pen(Theme.Accent, Math.Max(1, LogicalToDeviceUnits(2)));
            g.DrawRectangle(pen, frame.X, frame.Y, frame.Width, frame.Height);
            float size = LogicalToDeviceUnits(8);
            using var fill = new SolidBrush(Color.White);
            foreach (var (x, y) in new[] { (frame.Left, frame.Top), (frame.Right, frame.Top), (frame.Left, frame.Bottom), (frame.Right, frame.Bottom) })
            {
                var square = new RectangleF(x - size / 2, y - size / 2, size, size);
                g.FillRectangle(fill, square);
                g.DrawRectangle(pen, square.X, square.Y, square.Width, square.Height);
            }
        }
    }
}
