namespace LabelPrinter;

/// <summary>
/// Working on the label in the preview: clicking an element chooses it (with handles), dragging moves it,
/// dragging a handle sizes it, the arrow keys nudge it, and edges and middles line up with guides (Alt
/// drags freely; an optional grid). The first move hands the layout over from the app to the user: from
/// then on every element keeps the place it was given, until Format › Arrange automatically.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>
    /// The chosen element, by kind and place among its kind ("the second text"): stays right when the cards
    /// add or remove a code or picture, which moves the others in the list.
    /// </summary>
    private (Type Kind, int Nth)? _selection;

    /// <summary>A drag under way: what is dragged, from where, and the element as it was when it began.</summary>
    private sealed record CanvasDrag(Grip Grip, (Type Kind, int Nth) Target, PointF StartMm, Point StartScreen, LabelElement Start)
    {
        public bool Started { get; set; }
    }

    private CanvasDrag? _drag;
    private Guide[] _guides = [];

    /// <summary>How near (screen pixels) a handle or guide must be to catch the pointer.</summary>
    private int HandleReach => Px(7);

    private void WireCanvas()
    {
        _preview.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) CanvasDown(e.Location); };
        _preview.MouseMove += (_, e) => CanvasMove(e.Location);
        _preview.MouseUp += (_, _) => EndDrag();
        _preview.KeyDown += CanvasKey;
        _preview.LostFocus += (_, _) => _preview.Invalidate();
        _snapGrid.Changed += () => _preview.Invalidate();
    }

    /// <summary>A point on the canvas (screen pixels) in millimetres on the label.</summary>
    private PointF ToMm(Point p)
    {
        var r = LabelOnScreen();
        float k = PixelsPerMm;
        return new PointF((p.X - r.X) / k, (p.Y - r.Y) / k);
    }

    private static (Type Kind, int Nth) KeyOf(LabelDocument d, int index)
    {
        var kind = d.Elements[index].GetType();
        return (kind, d.Elements.Take(index).Count(e => e.GetType() == kind));
    }

    private static int IndexOf(LabelDocument d, (Type Kind, int Nth)? key)
    {
        if (key is not (Type kind, int nth)) return -1;
        for (int i = 0, seen = 0; i < d.Elements.Count; i++)
            if (d.Elements[i].GetType() == kind && seen++ == nth) return i;
        return -1;
    }

    /// <summary>A click: a handle of the chosen element, else the topmost element under the pointer, else nothing.</summary>
    private void CanvasDown(Point at)
    {
        var doc = CurrentDocument();
        var p = ToMm(at);
        float reach = HandleReach / PixelsPerMm;
        int chosen = IndexOf(doc, _selection);
        if (chosen >= 0)
        {
            var e = doc.Elements[chosen];
            var hit = ElementFrame.HitTest(e.Bounds, (float)e.Rotation, p, reach);
            if (hit is not (Grip.None or Grip.Body))
            {
                _drag = new CanvasDrag(hit, _selection!.Value, p, at, e);
                return;
            }
        }
        for (int i = doc.Elements.Count - 1; i >= 0; i--)
        {
            var e = doc.Elements[i];
            if (ElementFrame.HitTest(e.Bounds, (float)e.Rotation, p, reach, handles: false) != Grip.Body) continue;
            SelectElement(KeyOf(doc, i));
            _drag = new CanvasDrag(Grip.Body, _selection!.Value, p, at, e);
            return;
        }
        SelectElement(null);
    }

    private void CanvasMove(Point at)
    {
        if (_drag is not { } drag)
        {
            _preview.Cursor = CursorAt(at);
            return;
        }
        if (!drag.Started)
        {
            var size = SystemInformation.DragSize;
            if (Math.Abs(at.X - drag.StartScreen.X) < size.Width && Math.Abs(at.Y - drag.StartScreen.Y) < size.Height) return;
            drag.Started = true;
            TakeOverLayout();
        }
        DragTo(ToMm(at), ModifierKeys);
    }

    /// <summary>
    /// From now on the user places things: the app's layout becomes the elements' own boxes, so nothing
    /// jumps when the first element is moved.
    /// </summary>
    private void TakeOverLayout()
    {
        var doc = CurrentDocument();
        if (doc.AutoArrange) _arrangement = doc with { AutoArrange = false };
        UpdateArrangeCommands();
    }

    /// <summary>The drag's element moved or sized to follow the pointer at <paramref name="p"/> (mm).</summary>
    private void DragTo(PointF p, Keys modifiers)
    {
        if (_drag is not { } drag) return;
        var doc = CurrentDocument();
        int index = IndexOf(doc, drag.Target);
        if (index < 0) return;
        var start = drag.Start;
        float rotation = (float)start.Rotation;
        bool snap = (modifiers & Keys.Alt) == 0;
        float reach = HandleReach / PixelsPerMm;
        float grid = _snapGrid.Checked ? GridMm : 0;
        var targets = SnapTargets.For(new SizeF((float)doc.WidthMm, (float)doc.HeightMm), (float)doc.PaddingMm,
            doc.Elements.Where((_, i) => i != index).Select(e => ElementFrame.AxisBounds(e.Bounds, (float)e.Rotation)));

        RectangleF box;
        _guides = [];
        if (drag.Grip == Grip.Body)
        {
            var delta = new SizeF(p.X - drag.StartMm.X, p.Y - drag.StartMm.Y);
            if (snap) (delta, _guides) = Snapping.Move(ElementFrame.AxisBounds(start.Bounds, rotation), delta, targets, reach, grid);
            box = ElementDrag.Move(start.Bounds, delta);
        }
        else
        {
            bool keepAspect = start is PictureElement || (modifiers & Keys.Shift) != 0;
            box = ElementDrag.Resize(start.Bounds, rotation, drag.Grip, drag.StartMm, p, keepAspect);
            if (snap && !keepAspect && rotation % 360 == 0) (box, _guides) = Snapping.Resize(box, drag.Grip, targets, reach, grid);
        }
        PlaceElement(doc, index, box, rotation);
    }

    /// <summary>Puts element <paramref name="index"/> in a new box and redraws (undo records it when the drag ends).</summary>
    private void PlaceElement(LabelDocument doc, int index, RectangleF box, float rotation)
    {
        var list = doc.Elements.ToList();
        list[index] = list[index].Placed(box, rotation);
        _arrangement = doc with { Elements = list };
        UpdatePreview();
    }

    private void EndDrag()
    {
        bool moved = _drag?.Started == true;
        _drag = null;
        _guides = [];
        if (moved) UpdateTitle(); // one undo step for the whole drag
        _preview.Invalidate();
    }

    /// <summary>Arrow keys nudge the chosen element (0.5 mm, with Shift 5 mm, on the grid one grid step); Esc lets go of it.</summary>
    private void CanvasKey(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { SelectElement(null); return; }
        if (e.KeyCode == Keys.Delete) { DeleteSelected(); e.Handled = true; return; }
        float step = e.Shift ? 5f : _snapGrid.Checked ? GridMm : 0.5f;
        var delta = e.KeyCode switch
        {
            Keys.Left => new SizeF(-step, 0), Keys.Right => new SizeF(step, 0),
            Keys.Up => new SizeF(0, -step), Keys.Down => new SizeF(0, step),
            _ => SizeF.Empty,
        };
        if (delta.IsEmpty || IndexOf(CurrentDocument(), _selection) < 0) return;
        e.Handled = true;
        TakeOverLayout();
        var doc = CurrentDocument();
        int index = IndexOf(doc, _selection);
        var element = doc.Elements[index];
        PlaceElement(doc, index, ElementDrag.Move(element.Bounds, delta), (float)element.Rotation);
        UpdateTitle();
    }

    /// <summary>The pointer's shape: a sizing arrow along a handle's direction, a four-way arrow over an element.</summary>
    private Cursor CursorAt(Point at)
    {
        if (_label is null) return Cursors.Default;
        var doc = CurrentDocument();
        var p = ToMm(at);
        float reach = HandleReach / PixelsPerMm;
        int chosen = IndexOf(doc, _selection);
        if (chosen >= 0)
        {
            var e = doc.Elements[chosen];
            var hit = ElementFrame.HitTest(e.Bounds, (float)e.Rotation, p, reach);
            if (hit is not (Grip.None or Grip.Body))
                return ((int)MathF.Round(ElementFrame.Direction(hit, (float)e.Rotation) / 45) % 4) switch
                {
                    0 => Cursors.SizeNS, 1 => Cursors.SizeNESW, 2 => Cursors.SizeWE, _ => Cursors.SizeNWSE,
                };
        }
        return doc.Elements.Any(e => ElementFrame.HitTest(e.Bounds, (float)e.Rotation, p, reach, handles: false) == Grip.Body)
            ? Cursors.SizeAll : Cursors.Default;
    }
}
