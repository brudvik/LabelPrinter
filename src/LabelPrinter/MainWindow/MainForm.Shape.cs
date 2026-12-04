namespace LabelPrinter;

/// <summary>
/// The shape card: the kind of the chosen shape (line, frame, ellipse, triangle, diamond, star, arrow), how
/// thick it is drawn, whole, dashed or dotted, whether it is filled and with what (whole or a pattern),
/// (a frame) whether its corners are rounded, and (a line) its arrowheads. Shown only while the label has
/// a shape; it edits the one last chosen.
/// </summary>
public sealed partial class MainForm
{
    private sealed record ShapeChoice(ShapeKind Kind, string Name)
    {
        public override string ToString() => Name;
    }

    private Card? _shapeCard;
    private readonly SearchDropDown _shapeKind = new() { Dock = DockStyle.Fill };
    private readonly NumberBox _shapeStroke = new()
    {
        Minimum = 0.1m, Maximum = 10, Value = 0.5m, DecimalPlaces = 1, Increment = 0.1m, TextAlign = HorizontalAlignment.Right,
    };
    private readonly CheckBox _shapeFilled = new() { AutoSize = true };
    private readonly CheckBox _shapeRounded = new() { AutoSize = true };
    private readonly SearchDropDown _shapePattern = new() { Dock = DockStyle.Fill };
    private readonly SearchDropDown _shapeDash = new() { Dock = DockStyle.Fill };
    private readonly CheckBox _shapeStartArrow = new() { AutoSize = true };
    private readonly CheckBox _shapeEndArrow = new() { AutoSize = true };

    /// <summary>The line styles, in the order the drop-down lists them (as <see cref="LineDash"/>).</summary>
    private static string[] DashNames => [Strings.DashSolid, Strings.DashDashed, Strings.DashDotted];

    /// <summary>The fills, in the order the drop-down lists them (as <see cref="FillPattern"/>).</summary>
    private static string[] PatternNames => [Strings.PatternSolid, Strings.PatternStripes, Strings.PatternGrid, Strings.PatternDots, Strings.PatternGrey];

    /// <summary>Every kind of shape, in the order the card and the insert menus list them.</summary>
    private static ShapeChoice[] ShapeChoices =>
    [
        new(ShapeKind.Line, Strings.InsertLine),
        new(ShapeKind.Rectangle, Strings.InsertRectangle),
        new(ShapeKind.Ellipse, Strings.InsertEllipse),
        new(ShapeKind.Triangle, Strings.InsertTriangle),
        new(ShapeKind.Diamond, Strings.InsertDiamond),
        new(ShapeKind.Star, Strings.InsertStar),
        new(ShapeKind.Arrow, Strings.InsertArrow),
    ];

    /// <summary>The icon for a kind of shape.</summary>
    private static IconGlyph ShapeIcon(ShapeKind kind) => kind switch
    {
        ShapeKind.Line => Icons.Line,
        ShapeKind.Rectangle => Icons.Rectangle,
        ShapeKind.Triangle => Icons.Triangle,
        ShapeKind.Diamond => Icons.Diamond,
        ShapeKind.Star => Icons.Star,
        ShapeKind.Arrow => Icons.ArrowRight,
        _ => Icons.Ellipse,
    };

    private Control BuildShapeSection()
    {
        _shapeCard = new Card(Strings.ShapeHeader, Icons.Shapes, _icons, collapsible: true) { Visible = false };
        var section = _shapeCard.Body;
        _shapeKind.Items.AddRange(ShapeChoices);
        _shapeKind.SelectedIndex = 0;
        _shapeKind.Font = Font;
        _shapeKind.Height = _shapeKind.FittingHeight;
        _shapeKind.Margin = new Padding(0, Px(2), 0, Px(8));
        section.Controls.Add(_shapeKind);

        var stroke = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        stroke.Controls.Add(new Label { Text = Strings.ShapeStroke, AutoSize = true, Margin = new Padding(0, Px(5), Px(8), 0) });
        _shapeStroke.Width = Px(64);
        stroke.Controls.Add(_shapeStroke);
        section.Controls.Add(stroke);
        _shapeDash.Items.AddRange(DashNames);
        _shapeDash.SelectedIndex = 0;
        _shapeDash.Font = Font;
        _shapeDash.Height = _shapeDash.FittingHeight;
        _shapeDash.Margin = new Padding(0, Px(8), 0, 0);
        section.Controls.Add(_shapeDash);
        _shapeStartArrow.Text = Strings.ArrowAtStart;
        _shapeEndArrow.Text = Strings.ArrowAtEnd;
        _shapeStartArrow.Margin = new Padding(0, Px(8), 0, 0);
        _shapeEndArrow.Margin = new Padding(0, Px(4), 0, 0);
        section.Controls.Add(_shapeStartArrow);
        section.Controls.Add(_shapeEndArrow);
        _shapeFilled.Text = Strings.ShapeFilled;
        _shapeFilled.Margin = new Padding(0, Px(8), 0, 0);
        section.Controls.Add(_shapeFilled);
        _shapePattern.Items.AddRange(PatternNames);
        _shapePattern.SelectedIndex = 0;
        _shapePattern.Font = Font;
        _shapePattern.Height = _shapePattern.FittingHeight;
        _shapePattern.Margin = new Padding(Px(20), Px(4), 0, 0); // under "Filled", which it belongs to
        section.Controls.Add(_shapePattern);
        _shapeRounded.Text = Strings.ShapeRounded;
        _shapeRounded.Margin = new Padding(0, Px(4), 0, 0);
        section.Controls.Add(_shapeRounded);

        // Each change is made on every chosen shape (see MainForm.MultiEdit.cs), then on the one the card edits.
        void On(Func<ShapeElement, ShapeElement> change) { SpreadToChosen(change); ShapeCardChanged(); }
        _shapeKind.SelectedIndexChanged += (_, _) => On(s => s with { Shape = (_shapeKind.SelectedItem as ShapeChoice)?.Kind ?? s.Shape });
        _shapeStroke.ValueChanged += (_, _) => On(s => s with { StrokeMm = _shapeStroke.Value });
        _shapeFilled.CheckedChanged += (_, _) => On(s => s with { Filled = _shapeFilled.Checked });
        _shapeRounded.CheckedChanged += (_, _) => On(s => s with { Rounded = _shapeRounded.Checked });
        _shapePattern.SelectedIndexChanged += (_, _) => On(s => s with { Pattern = (FillPattern)Math.Max(0, _shapePattern.SelectedIndex) });
        _shapeDash.SelectedIndexChanged += (_, _) => On(s => s with { Dash = (LineDash)Math.Max(0, _shapeDash.SelectedIndex) });
        _shapeStartArrow.CheckedChanged += (_, _) => On(s => s with { StartArrow = _shapeStartArrow.Checked });
        _shapeEndArrow.CheckedChanged += (_, _) => On(s => s with { EndArrow = _shapeEndArrow.Checked });
        return _shapeCard;
    }

    /// <summary>Shows the edited shape in the card, and the card only while the label has a shape.</summary>
    private void FillShapeCard(LabelDocument d)
    {
        if (_shapeCard is null) return;
        var shape = d.Nth<ShapeElement>(_editing.Shape);
        _shapeCard.Visible = shape is not null;
        if (shape is null) return;
        _shapeKind.SelectedIndex = Math.Max(0, _shapeKind.Items.Cast<ShapeChoice>().ToList().FindIndex(c => c.Kind == shape.Shape));
        _shapeStroke.Value = Math.Clamp(shape.StrokeMm, _shapeStroke.Minimum, _shapeStroke.Maximum);
        _shapeFilled.Checked = shape.Filled;
        _shapeRounded.Checked = shape.Rounded;
        _shapePattern.SelectedIndex = (int)shape.Pattern;
        _shapeDash.SelectedIndex = (int)shape.Dash;
        _shapeStartArrow.Checked = shape.StartArrow;
        _shapeEndArrow.Checked = shape.EndArrow;
        UpdateShapeCard();
    }

    /// <summary>A line has no inside to fill; the card's summary names the kind.</summary>
    private void UpdateShapeCard()
    {
        var kind = (_shapeKind.SelectedItem as ShapeChoice)?.Kind ?? ShapeKind.Line;
        _shapeFilled.Enabled = kind != ShapeKind.Line;
        _shapePattern.Visible = kind != ShapeKind.Line && _shapeFilled.Checked; // a pattern only fills
        _shapeRounded.Visible = kind == ShapeKind.Rectangle; // only a frame has corners
        _shapeStartArrow.Visible = _shapeEndArrow.Visible = kind == ShapeKind.Line; // only a line has ends
        // A whole fill has no outline to draw; a pattern is drawn with one round it.
        bool outlined = kind == ShapeKind.Line || !_shapeFilled.Checked || _shapePattern.SelectedIndex > 0;
        _shapeDash.Enabled = outlined;
        _shapeStroke.Enabled = outlined;
        if (_shapeCard is null) return;
        int count = _arrangement.Elements.OfType<ShapeElement>().Count();
        string name = (_shapeKind.SelectedItem as ShapeChoice)?.Name ?? "";
        _shapeCard.Badge = count > 1 ? string.Format(Strings.CardNth, _editing.Shape + 1, count) : null;
        _shapeCard.Summary = name;
    }

    /// <summary>The card was changed by the user: the edited shape takes its values.</summary>
    private void ShapeCardChanged()
    {
        UpdateShapeCard();
        if (_loading) return;
        var doc = CurrentDocument();
        var shape = doc.Nth<ShapeElement>(_editing.Shape);
        if (shape is null) return;
        var list = doc.Elements.ToList();
        list[list.IndexOf(shape)] = shape with
        {
            Shape = (_shapeKind.SelectedItem as ShapeChoice)?.Kind ?? ShapeKind.Line,
            StrokeMm = _shapeStroke.Value,
            Filled = _shapeFilled.Checked,
            Rounded = _shapeRounded.Checked,
            Pattern = (FillPattern)Math.Max(0, _shapePattern.SelectedIndex),
            Dash = (LineDash)Math.Max(0, _shapeDash.SelectedIndex),
            StartArrow = _shapeStartArrow.Checked,
            EndArrow = _shapeEndArrow.Checked,
        };
        _arrangement = doc with { Elements = list };
        UpdatePreview();
        UpdateTitle();
    }
}
