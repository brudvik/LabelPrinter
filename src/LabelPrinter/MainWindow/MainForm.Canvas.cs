namespace LabelPrinter;

/// <summary>
/// Working on the label in the preview: clicking an element chooses it (a group whole), Shift/Ctrl-click
/// adds or removes, dragging on empty label draws a selection rectangle; dragging moves what is chosen,
/// dragging a handle sizes it (several at once in step), the arrow keys nudge it, and edges and middles
/// line up with guides (Alt drags freely; an optional grid). A double click chooses one member of a group,
/// or types a text right on the label (MainForm.TextInPlace.cs).
/// The first move hands the layout over from the app to the user, until Format › Arrange automatically.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>
    /// A drag under way: the grip, where it began, the dragged elements as they were (by place in the list,
    /// which a drag does not change), and the box around them then. <see cref="Reselect"/>: a click on one
    /// of several chosen elements that does not move chooses that one (its group) alone.
    /// </summary>
    private sealed record CanvasDrag(Grip Grip, PointF StartMm, Point StartScreen, List<(int Index, LabelElement Start)> Items, RectangleF StartBox)
    {
        public bool Started { get; set; }
        public int Reselect { get; init; } = -1;
    }

    private CanvasDrag? _drag;
    private Guide[] _guides = [];

    /// <summary>How near (screen pixels) a handle or guide must be to catch the pointer.</summary>
    private int HandleReach => Px(7);

    private void WireCanvas()
    {
        _preview.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) CanvasDown(e.Location, ModifierKeys); };
        _preview.MouseMove += (_, e) => { TrackPointer(e.Location); CanvasMove(e.Location); };
        _preview.MouseLeave += (_, _) => TrackPointer(null);
        _preview.MouseUp += (_, e) => { if (e.Button == MouseButtons.Left) EndDrag(); };
        _preview.MouseDoubleClick += (_, e) => { if (e.Button == MouseButtons.Left) CanvasDoubleClick(e.Location); };
        _preview.KeyDown += CanvasKey;
        _preview.LostFocus += (_, _) => _preview.Invalidate();
        _preview.Resize += (_, _) => EndTextInPlace(); // the label moves; the box would be left behind
        _snapGrid.Changed += () => _preview.Invalidate();
        _showRulers.Changed += () => _preview.Invalidate();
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

    /// <summary>
    /// The handle of what is chosen under <paramref name="p"/>: the turning handle, or one element's own
    /// handles, or those of the box around several. None when the pointer is not on a handle.
    /// </summary>
    private Grip GripAt(LabelDocument doc, List<int> chosen, PointF p, float reach, out float rotation)
    {
        rotation = 0;
        if (chosen.Count == 0 || chosen.All(i => doc.Elements[i].Locked)) return Grip.None; // locked: no handles to take
        var box = ChosenFrame(doc, chosen, out rotation);
        var turn = TurnHandleAt(box, rotation);
        if (MathF.Sqrt((turn.X - p.X) * (turn.X - p.X) + (turn.Y - p.Y) * (turn.Y - p.Y)) <= reach) return Grip.Rotate;
        return ElementFrame.HitTest(box, rotation, p, reach) is var g and not Grip.Body ? g : Grip.None;
    }

    private CanvasDrag NewDrag(LabelDocument doc, Grip grip, PointF p, Point at, int reselect = -1)
    {
        var items = SelectedIndices(doc).Where(i => !doc.Elements[i].Locked).Select(i => (i, doc.Elements[i])).ToList();
        return new CanvasDrag(grip, p, at, items, SelectionBox.Around(items.Select(x => x.Item2))) { Reselect = reselect };
    }

    private void CanvasDown(Point at, Keys modifiers)
    {
        var doc = CurrentDocument();
        var p = ToMm(at);
        float reach = HandleReach / PixelsPerMm;
        var chosen = SelectedIndices(doc);
        var grip = GripAt(doc, chosen, p, reach, out _);
        if (grip != Grip.None)
        {
            _drag = NewDrag(doc, grip, p, at);
            return;
        }
        bool adds = (modifiers & (Keys.Shift | Keys.Control)) != 0;
        int touched = ElementHit.Topmost(doc.Elements, p, reach);
        if (touched >= 0)
        {
            int reselect = -1;
            if (adds)
            {
                ToggleInSelection(doc, touched);
                if (!SelectedIndices(CurrentDocument()).Contains(touched)) return; // just taken out of the choice
            }
            else if (!chosen.Contains(touched)) SelectWithGroup(doc, touched);
            else reselect = touched;
            _drag = NewDrag(CurrentDocument(), Grip.Body, p, at, reselect);
            return;
        }
        if (!adds) SelectElement(null);
        _bandStart = _bandEnd = p;
        _bandAdds = adds;
    }

    /// <summary>
    /// A double click chooses the one element under the pointer, even inside a group; on a text chosen alone
    /// (or one outside any group) it opens the text for typing right on the label.
    /// </summary>
    private void CanvasDoubleClick(Point at)
    {
        _drag = null; // the second click's drag must not choose the whole group again when it ends
        var doc = CurrentDocument();
        int touched = ElementHit.Topmost(doc.Elements, ToMm(at), HandleReach / PixelsPerMm);
        if (touched < 0) return;
        bool alone = doc.Elements[touched].Group == 0 || SelectedIndices(doc) is [var only] && only == touched;
        if (alone && doc.Elements[touched] is TextElement) BeginTextInPlace(touched);
        else SelectElement(KeyOf(doc, touched));
    }

    private void CanvasMove(Point at)
    {
#if DEBUG
        if (_snapshotRun) return; // a snapshot holds its own drag; the real pointer must not move it
#endif
        if (_bandStart is not null)
        {
            _bandEnd = ToMm(at);
            _preview.Invalidate();
            return;
        }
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

    /// <summary>The dragged elements moved or sized to follow the pointer at <paramref name="p"/> (mm).</summary>
    private void DragTo(PointF p, Keys modifiers)
    {
        if (_drag is not { Items.Count: > 0 } drag) return;
        var doc = CurrentDocument();
        if (drag.Items.Any(x => x.Index >= doc.Elements.Count)) return;
        bool snap = (modifiers & Keys.Alt) == 0;
        float reach = HandleReach / PixelsPerMm;
        float grid = _snapGrid.Checked ? GridMm : 0;
        var dragged = drag.Items.Select(x => x.Index).ToHashSet();
        var targets = SnapTargets.For(new SizeF((float)doc.WidthMm, (float)doc.HeightMm), (float)doc.PaddingMm,
            doc.Elements.Where((e, i) => !dragged.Contains(i) && !e.Hidden).Select(e => ElementFrame.AxisBounds(e.Bounds, (float)e.Rotation)));

        (_guides, _gaps) = ([], []);
        var placed = new Dictionary<int, LabelElement>();
        if (drag.Grip == Grip.Rotate) placed = TurnTo(drag, p, modifiers);
        else if (drag.Grip == Grip.Body)
        {
            var delta = new SizeF(p.X - drag.StartMm.X, p.Y - drag.StartMm.Y);
            if (snap) (delta, _guides, _gaps) = Snapping.Move(drag.StartBox, delta, targets, reach, grid);
            foreach (var (index, start) in drag.Items)
                placed[index] = start.Placed(ElementDrag.Move(start.Bounds, delta), (float)start.Rotation);
        }
        else if (drag.Items.Count == 1)
        {
            var (index, start) = drag.Items[0];
            float rotation = (float)start.Rotation;
            bool keepAspect = start is PictureElement || (modifiers & Keys.Shift) != 0;
            var box = ElementDrag.Resize(start.Bounds, rotation, drag.Grip, drag.StartMm, p, keepAspect);
            if (snap && !keepAspect && rotation % 360 == 0) (box, _guides) = Snapping.Resize(box, drag.Grip, targets, reach, grid);
            placed[index] = start.Placed(box, rotation);
        }
        else
        {
            // Several at once: the box around them is sized (keeping its proportions at a corner, unless
            // Shift), and every element in it scales in step.
            var box = ElementDrag.Resize(drag.StartBox, 0, drag.Grip, drag.StartMm, p, keepAspect: (modifiers & Keys.Shift) == 0);
            foreach (var (index, start) in drag.Items)
                placed[index] = SelectionBox.Scale(start, drag.StartBox, box);
        }
        PlaceElements(doc, placed);
    }

    /// <summary>Puts elements in new boxes and redraws (undo records it when the drag ends).</summary>
    private void PlaceElements(LabelDocument doc, IReadOnlyDictionary<int, LabelElement> placed)
    {
        var list = doc.Elements.ToList();
        foreach (var (index, element) in placed) list[index] = element;
        _arrangement = doc with { Elements = list };
        UpdatePreview();
    }

    private void EndDrag()
    {
        if (_bandStart is not null)
        {
            EndBand();
            return;
        }
        bool moved = _drag?.Started == true;
        int reselect = _drag?.Reselect ?? -1;
        _drag = null;
        (_guides, _gaps) = ([], []);
        _turnShown = null;
        if (moved) UpdateTitle(); // one undo step for the whole drag
        else if (reselect >= 0) SelectWithGroup(CurrentDocument(), reselect);
        _preview.Invalidate();
    }

    /// <summary>
    /// Keys on the label: arrows nudge what is chosen (0.5 mm, with Shift 5 mm, on the grid one grid step),
    /// Delete deletes it, Ctrl+A chooses everything, Ctrl+C/X/V copy, cut and paste, Esc lets go.
    /// </summary>
    private void CanvasKey(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { SelectElement(null); return; }
        if (e.KeyCode == Keys.Delete) { DeleteSelected(); e.Handled = true; return; }
        if (e.KeyCode == Keys.A && e.Control) { SelectAll(); e.Handled = true; return; }
        if (e.Control && e.KeyCode is Keys.C or Keys.X or Keys.V) // the label's own clipboard; text boxes keep theirs
        {
            if (e.KeyCode == Keys.C) CopySelected(); else if (e.KeyCode == Keys.X) CutSelected(); else Paste();
            e.Handled = e.SuppressKeyPress = true;
            return;
        }
        if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.F2) && SelectedIndices(CurrentDocument()) is [var one]
            && CurrentDocument().Elements[one] is TextElement)
        {
            BeginTextInPlace(one);
            e.Handled = e.SuppressKeyPress = true;
            return;
        }
        float step = e.Shift ? 5f : _snapGrid.Checked ? GridMm : 0.5f;
        var delta = e.KeyCode switch
        {
            Keys.Left => new SizeF(-step, 0), Keys.Right => new SizeF(step, 0),
            Keys.Up => new SizeF(0, -step), Keys.Down => new SizeF(0, step),
            _ => SizeF.Empty,
        };
        if (delta.IsEmpty || SelectedIndices(CurrentDocument()).Count == 0) return;
        e.Handled = true;
        TakeOverLayout();
        var doc = CurrentDocument();
        PlaceElements(doc, SelectedIndices(doc).Where(i => !doc.Elements[i].Locked).ToDictionary(i => i,
            i => doc.Elements[i].Placed(ElementDrag.Move(doc.Elements[i].Bounds, delta), (float)doc.Elements[i].Rotation)));
        UpdateTitle();
    }

    /// <summary>The pointer's shape: a sizing arrow along a handle's direction, a four-way arrow over an element.</summary>
    private Cursor CursorAt(Point at)
    {
        if (_label is null) return Cursors.Default;
        var doc = CurrentDocument();
        var p = ToMm(at);
        float reach = HandleReach / PixelsPerMm;
        var grip = GripAt(doc, SelectedIndices(doc), p, reach, out float rotation);
        if (grip == Grip.Rotate) return Cursors.Hand;
        if (grip != Grip.None)
            return ((int)MathF.Round(ElementFrame.Direction(grip, rotation) / 45) % 4) switch
            {
                0 => Cursors.SizeNS, 1 => Cursors.SizeNESW, 2 => Cursors.SizeWE, _ => Cursors.SizeNWSE,
            };
        return ElementHit.Topmost(doc.Elements, p, reach) >= 0 ? Cursors.SizeAll : Cursors.Default;
    }
}
