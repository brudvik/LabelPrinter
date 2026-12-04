namespace LabelPrinter;

/// <summary>
/// The contextual Format tab, shown on the ribbon only while something is chosen and named after it (Text
/// Format, Shape Format …): where it is and how big, in millimetres (X, Y, width, height, angle), how it is
/// arranged (order, group, align, turn) and the chosen kind's own common settings. The cards keep what
/// needs more room; the tab and the cards edit the same values.
/// </summary>
public sealed partial class MainForm
{
    private RibbonPage? _formatPage;
    private ToolStrip? _formatShapeGroup, _formatTextGroup;
    private readonly NumberBox _placeX = Num(-999, 999, 0, 1), _placeY = Num(-999, 999, 0, 1);
    private readonly NumberBox _placeW = Num(0.5m, 999, 10, 1), _placeH = Num(0.5m, 999, 10, 1);
    private readonly NumberBox _placeAngle = Num(0, 359, 0, 0);
    private readonly NumberBox _formatStroke = Num(0.1m, 10, 0.5m, 1);
    // The text's line spacing (a share of the font's line height) and letter spacing (% of its size).
    private readonly NumberBox _lineSpacing = Num(0.5m, 3, 1, 1), _letterSpacing = Num(-30, 200, 0, 0);
    private ToolStripButton? _formatFilled, _formatRounded, _formatStartArrow, _formatEndArrow;
    private ToolStripDropDownButton? _formatPattern;
    private ToolStripMenuItem[] _formatPatterns = [];
    private ToolStripMenuItem[] _formatDashes = [];
    private bool _fillingFormat;

    private void BuildFormatPage(Ribbon ribbon)
    {
        var page = _formatPage = ribbon.AddPage(Strings.FormatShape, contextual: true);
        _placeX.Increment = _placeY.Increment = _placeW.Increment = _placeH.Increment = 0.5m;
        _placeAngle.Increment = 15;
        _formatStroke.Increment = 0.1m;
        ToolStripItem Field(NumberBox box, string tip)
        {
            box.ValueChanged += (_, _) => FormatPlaceChanged();
            return Host(box, 62, tip);
        }
        page.AddGroup(Strings.GroupPlace,
            new ToolStripLabel("X"), Field(_placeX, Strings.PlaceXTip), new ToolStripLabel("Y"), Field(_placeY, Strings.PlaceYTip),
            new ToolStripSeparator(),
            new ToolStripLabel(Strings.PlaceW), Field(_placeW, Strings.PlaceWTip), new ToolStripLabel(Strings.PlaceH), Field(_placeH, Strings.PlaceHTip),
            new ToolStripSeparator(),
            new ToolStripLabel(null, _icons.Glyph(Icons.Rotate)) { ToolTipText = Strings.PlaceAngleTip }, Field(_placeAngle, Strings.PlaceAngleTip));

        page.AddGroup(Strings.GroupArrange,
            BigMenu(Strings.MenuOrder, Icons.ToFront, OrderItems(shortcuts: false)),
            BigMenu(Strings.MenuGroup, Icons.Layers, GroupItems(shortcuts: false)),
            BigMenu(Strings.MenuAlign, Icons.ObjectLeft, AlignItems()),
            BigMenu(Strings.MenuTurn, Icons.Rotate, TurnItems(shortcuts: false)));

        var editText = BigButton(Strings.EditTextInPlace, Icons.TextSection, () =>
        {
            int i = IndexOf(CurrentDocument(), _selection);
            if (i >= 0 && CurrentDocument().Elements[i] is TextElement) BeginTextInPlace(i);
        }, $"{Strings.EditTextInPlace} (F2)");
        _lineSpacing.Increment = 0.1m;
        _letterSpacing.Increment = 5;
        _formatTextGroup = page.AddGroup(Strings.TextHeader, editText,
            new ToolStripLabel(null, _icons.Glyph(Icons.LineSpacing)) { ToolTipText = Strings.LineSpacingTip }, Host(_lineSpacing, 56, Strings.LineSpacingTip),
            new ToolStripLabel(null, _icons.Glyph(Icons.LetterSpacing)) { ToolTipText = Strings.LetterSpacingTip }, Host(_letterSpacing, 56, Strings.LetterSpacingTip),
            _textOnBlack.Button);

        ToolStripButton Toggle(string text, IconGlyph icon, CheckBox card) =>
            new(text, _icons.Glyph(icon), (_, _) => card.Checked = !card.Checked) { ToolTipText = text, DisplayStyle = ToolStripItemDisplayStyle.ImageAndText };
        _formatDashes = [.. DashNames.Select((name, i) => new ToolStripMenuItem(name, null, (_, _) => _shapeDash.SelectedIndex = i))];
        _formatStroke.ValueChanged += (_, _) => { if (!_fillingFormat) _shapeStroke.Value = _formatStroke.Value; };
        _formatFilled = Toggle(Strings.ShapeFilled, Icons.Square, _shapeFilled);
        _formatRounded = Toggle(Strings.ShapeRounded, Icons.Rectangle, _shapeRounded);
        _formatPatterns = [.. PatternNames.Select((name, i) => new ToolStripMenuItem(name, null, (_, _) => _shapePattern.SelectedIndex = i))];
        _formatPattern = SmallMenu(Strings.FillPatternHeader, Icons.FillPattern, _formatPatterns);
        _formatStartArrow = Toggle(Strings.ArrowAtStart, Icons.ArrowLeft, _shapeStartArrow);
        _formatEndArrow = Toggle(Strings.ArrowAtEnd, Icons.ArrowRight, _shapeEndArrow);
        _formatShapeGroup = page.AddGroup(Strings.ShapeHeader,
            new ToolStripLabel(null, _icons.Glyph(Icons.LineStyle)) { ToolTipText = Strings.ShapeStroke }, Host(_formatStroke, 62, Strings.ShapeStroke),
            SmallMenu(Strings.LineStyle, Icons.LineDashes, _formatDashes),
            _formatFilled, _formatPattern, _formatRounded, _formatStartArrow, _formatEndArrow);
    }

    /// <summary>
    /// Shows the Format tab while something is chosen, named after the kind chosen, with its values; hides it
    /// when nothing is. Called whenever the label or what is chosen changes.
    /// </summary>
    private void UpdateFormatTab()
    {
        if (_formatPage is null || _ribbon is null) return;
        var doc = _arrangement;
        var chosen = SelectedIndices(doc);
        if (chosen.Count == 0)
        {
            _ribbon.ShowContextual(_formatPage, null);
            return;
        }
        int primary = IndexOf(doc, _selection);
        if (primary < 0 || !chosen.Contains(primary)) primary = chosen[^1];
        var kinds = chosen.Select(i => doc.Elements[i].GetType()).Distinct().ToList();
        var main = doc.Elements[primary];
        _ribbon.ShowContextual(_formatPage, kinds.Count > 1 ? Strings.FormatMany : main switch
        {
            TextElement => Strings.FormatText,
            CodeElement => Strings.FormatCode,
            PictureElement => Strings.FormatPicture,
            _ => Strings.FormatShape,
        });

        _fillingFormat = true;
        try
        {
            bool one = chosen.Count == 1;
            var box = one ? main.Bounds : SelectionBox.Around(chosen.Select(i => doc.Elements[i]));
            Set(_placeX, (decimal)box.X);
            Set(_placeY, (decimal)box.Y);
            Set(_placeW, (decimal)box.Width);
            Set(_placeH, (decimal)box.Height);
            Set(_placeAngle, one ? main.Rotation : 0);
            _placeW.Enabled = _placeH.Enabled = _placeAngle.Enabled = one; // several move together; size and turn one at a time

            _formatTextGroup!.Parent!.Visible = main is TextElement;
            _formatShapeGroup!.Parent!.Visible = main is ShapeElement;
            if (main is ShapeElement shape)
            {
                Set(_formatStroke, shape.StrokeMm);
                _formatStroke.Enabled = _shapeStroke.Enabled;
                for (int i = 0; i < _formatDashes.Length; i++) _formatDashes[i].Checked = (int)shape.Dash == i;
                _formatFilled!.Checked = shape.Filled;
                _formatFilled.Visible = shape.Shape != ShapeKind.Line;
                for (int i = 0; i < _formatPatterns.Length; i++) _formatPatterns[i].Checked = (int)shape.Pattern == i;
                _formatPattern!.Visible = shape.Shape != ShapeKind.Line && shape.Filled;
                _formatRounded!.Checked = shape.Rounded;
                _formatRounded.Visible = shape.Shape == ShapeKind.Rectangle;
                _formatStartArrow!.Checked = shape.StartArrow;
                _formatEndArrow!.Checked = shape.EndArrow;
                _formatStartArrow.Visible = _formatEndArrow.Visible = shape.Shape == ShapeKind.Line;
                // A command shown or hidden while the tab is open (Fill, once Filled is ticked): the strip does not
                // lay itself out for that, so the group would keep its old width and cut the command off.
                _formatShapeGroup.PerformLayout();
            }
        }
        finally { _fillingFormat = false; }

        static void Set(NumberBox box, decimal value) => box.Value = Math.Clamp(Math.Round(value, box.DecimalPlaces), box.Minimum, box.Maximum);
    }

    /// <summary>
    /// A position, size or angle field was changed: one chosen element takes all five; several move together
    /// so the box around them starts at X, Y.
    /// </summary>
    private void FormatPlaceChanged()
    {
        if (_fillingFormat || _loading) return;
        var doc = CurrentDocument();
        var chosen = MovableIndices(doc);
        if (chosen.Count == 0) return;
        TakeOverLayout();
        doc = CurrentDocument();
        if (chosen.Count == 1)
        {
            var e = doc.Elements[chosen[0]];
            var bounds = new RectangleF((float)_placeX.Value, (float)_placeY.Value, (float)_placeW.Value, (float)_placeH.Value);
            PlaceElements(doc, new Dictionary<int, LabelElement> { [chosen[0]] = e.Placed(bounds, (float)_placeAngle.Value) });
        }
        else
        {
            var box = SelectionBox.Around(chosen.Select(i => doc.Elements[i]));
            var by = new SizeF((float)_placeX.Value - box.X, (float)_placeY.Value - box.Y);
            PlaceElements(doc, chosen.ToDictionary(i => i, i => doc.Elements[i].Placed(
                ElementDrag.Move(doc.Elements[i].Bounds, by), (float)doc.Elements[i].Rotation)));
        }
        UpdateTitle();
    }
}
