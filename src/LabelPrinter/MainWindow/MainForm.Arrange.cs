namespace LabelPrinter;

/// <summary>
/// Format › Align and Turn, also on the label's right-click menu: lining up what is chosen by a side or a
/// middle (several: with each other; one: on the label, inside its margin), spacing three or more evenly,
/// and turning by a quarter or back to straight. A whole group chosen moves as one thing.
/// </summary>
public sealed partial class MainForm
{
    private readonly List<ToolStripItem> _distributeCommands = []; // need three or more things

    /// <summary>The Align submenu's items (each call makes new ones).</summary>
    private ToolStripItem[] AlignItems()
    {
        ToolStripMenuItem Align(string text, IconGlyph icon, AlignTo how)
        {
            var item = new ToolStripMenuItem(text, _icons.Glyph(icon), (_, _) => AlignSelected(how));
            _elementCommands.Add(item);
            return item;
        }
        ToolStripMenuItem Spread(string text, IconGlyph icon, bool horizontal)
        {
            var item = new ToolStripMenuItem(text, _icons.Glyph(icon), (_, _) => DistributeSelected(horizontal));
            _distributeCommands.Add(item);
            return item;
        }
        ToolStripItem[] items = [
            Align(Strings.AlignLefts, Icons.ObjectLeft, AlignTo.Left),
            Align(Strings.AlignCentres, Icons.ObjectCenter, AlignTo.Center),
            Align(Strings.AlignRights, Icons.ObjectRight, AlignTo.Right),
            new ToolStripSeparator(),
            Align(Strings.AlignTops, Icons.AlignTop, AlignTo.Top),
            Align(Strings.AlignMiddles, Icons.AlignMiddle, AlignTo.Middle),
            Align(Strings.AlignBottoms, Icons.AlignBottom, AlignTo.Bottom),
            new ToolStripSeparator(),
            Spread(Strings.DistributeAcross, Icons.DistributeH, horizontal: true),
            Spread(Strings.DistributeDown, Icons.DistributeV, horizontal: false),
        ];
        UpdateElementCommands();
        return items;
    }

    /// <summary>The Turn submenu's items: a quarter right (Ctrl+R) or left (Ctrl+Shift+R), or straight.</summary>
    private ToolStripItem[] TurnItems(bool shortcuts)
    {
        ToolStripMenuItem Turn(string text, IconGlyph? icon, float? by, Keys keys)
        {
            var item = new ToolStripMenuItem(text, icon is { } i ? _icons.Glyph(i) : null, (_, _) => TurnSelected(by));
            if (shortcuts && keys != Keys.None) item.ShortcutKeys = keys;
            _elementCommands.Add(item);
            return item;
        }
        ToolStripItem[] items = [
            Turn(Strings.TurnRight, Icons.Rotate, 90, Keys.Control | Keys.R),
            Turn(Strings.TurnLeft, Icons.RotateLeft, -90, Keys.Control | Keys.Shift | Keys.R),
            Turn(Strings.TurnStraight, null, null, Keys.None),
        ];
        UpdateElementCommands();
        return items;
    }

    /// <summary>
    /// What is chosen as things that move as one: a group chosen whole is one thing, anything else (an
    /// element, or a member chosen alone) its own; each with the box round it as drawn.
    /// </summary>
    private List<(List<int> Members, RectangleF Box)> ChosenThings(LabelDocument doc)
    {
        var chosen = SelectedIndices(doc);
        var things = new List<(List<int>, RectangleF)>();
        var done = new HashSet<int>();
        foreach (int i in chosen)
        {
            if (!done.Add(i)) continue;
            var group = LayerOrder.GroupOf(doc.Elements, i);
            var members = group.Count > 1 && group.All(chosen.Contains) ? group : [i];
            done.UnionWith(members);
            things.Add((members, SelectionBox.Around(members.Select(m => doc.Elements[m]))));
        }
        return things;
    }

    private static RectangleF LabelArea(LabelDocument doc) => new(0, 0, (float)doc.WidthMm, (float)doc.HeightMm);

    /// <summary>Moves each thing by its step, never off the label (one undo step for all).</summary>
    private void MoveThings(LabelDocument doc, List<(List<int> Members, RectangleF Box)> things, SizeF[] moves)
    {
        moves = Alignment.KeepOn([.. things.Select(t => t.Box)], moves, LabelArea(doc));
        if (moves.All(m => m.IsEmpty)) return;
        TakeOverLayout();
        doc = CurrentDocument();
        var placed = new Dictionary<int, LabelElement>();
        for (int t = 0; t < things.Count; t++)
            foreach (int i in things[t].Members)
                placed[i] = doc.Elements[i].Placed(ElementDrag.Move(doc.Elements[i].Bounds, moves[t]), (float)doc.Elements[i].Rotation);
        PlaceElements(doc, placed);
        UpdateTitle();
    }

    private void AlignSelected(AlignTo how)
    {
        var doc = CurrentDocument();
        var things = ChosenThings(doc);
        if (things.Count == 0) return;
        // One thing lines up on the label, inside its margin; several on the box around them all, as far as
        // that box lies on the label (a turned text sticking out must not pull the rest off it).
        float m = (float)doc.PaddingMm;
        var reference = things.Count == 1
            ? new RectangleF(m, m, (float)doc.WidthMm - 2 * m, (float)doc.HeightMm - 2 * m)
            : RectangleF.Intersect(SelectionBox.Around(things.SelectMany(t => t.Members).Select(i => doc.Elements[i])), LabelArea(doc));
        if (reference.IsEmpty) reference = LabelArea(doc);
        MoveThings(doc, things, Alignment.Align([.. things.Select(t => t.Box)], reference, how));
    }

    private void DistributeSelected(bool horizontal)
    {
        var doc = CurrentDocument();
        var things = ChosenThings(doc);
        MoveThings(doc, things, Alignment.Distribute([.. things.Select(t => t.Box)], horizontal));
    }

    /// <summary>
    /// Turns what is chosen by <paramref name="by"/> degrees (several round the middle of the box around
    /// them), or with null sets each straight again.
    /// </summary>
    private void TurnSelected(float? by)
    {
        var doc = CurrentDocument();
        var chosen = SelectedIndices(doc);
        if (chosen.Count == 0) return;
        TakeOverLayout();
        doc = CurrentDocument();
        var pivot = ElementFrame.Centre(SelectionBox.Around(chosen.Select(i => doc.Elements[i])));
        PlaceElements(doc, chosen.ToDictionary(i => i, i => by is float d
            ? ElementTurn.TurnAbout(doc.Elements[i], chosen.Count == 1 ? ElementFrame.Centre(doc.Elements[i].Bounds) : pivot, d)
            : doc.Elements[i].Placed(doc.Elements[i].Bounds, 0)));
        UpdateTitle();
    }
}
