namespace LabelPrinter;

/// <summary>
/// The elements on the label as things of their own: choosing one (its card then edits it), Insert (a
/// text, code, picture, motif or shape, placed in the middle of the label and chosen), Duplicate and
/// Delete. Inserting hands the layout over to the user, as moving does.
/// </summary>
public sealed partial class MainForm
{
    private readonly List<ToolStripItem> _elementCommands = []; // Duplicate and Delete: only with an element chosen

    /// <summary>
    /// Chooses an element (null: none). The card for its kind then edits it, and opens, so what is clicked
    /// on the label is what the column shows.
    /// </summary>
    private void SelectElement((Type Kind, int Nth)? key)
    {
        _selection = key;
        if (key is (Type kind, int nth))
        {
            var next = EditingFor(kind, nth);
            if (next != _editing)
            {
                var doc = CurrentDocument(); // the cards' state, before they switch to another element
                _editing = next;
                RefillCards(doc);
            }
            OpenCardFor(kind);
        }
        UpdateElementCommands();
        UpdateLayers();
        _preview.Invalidate();
    }

    /// <summary>What the cards edit once the <paramref name="nth"/> element of <paramref name="kind"/> is chosen.</summary>
    private EditTargets EditingFor(Type kind, int nth) =>
        kind == typeof(TextElement) ? _editing with { Text = nth }
        : kind == typeof(CodeElement) ? _editing with { Code = nth }
        : kind == typeof(PictureElement) ? _editing with { Picture = nth }
        : kind == typeof(ShapeElement) ? _editing with { Shape = nth }
        : _editing;

    /// <summary>Shows <paramref name="doc"/> in the cards (not a change of its own: nothing is recorded).</summary>
    private void RefillCards(LabelDocument doc)
    {
        bool wasLoading = _loading;
        _loading = true;
        try
        {
            _arrangement = doc;
            FillCards(doc);
        }
        finally
        {
            _loading = wasLoading;
        }
    }

    /// <summary>
    /// Opens the card for the chosen kind and closes the other element cards, so the column stays short
    /// enough for the layers card to show below them.
    /// </summary>
    private void OpenCardFor(Type kind)
    {
        var open = kind == typeof(CodeElement) ? _codeCard
            : kind == typeof(PictureElement) ? _pictureCard
            : kind == typeof(ShapeElement) ? _shapeCard
            : null;
        foreach (var card in new[] { _codeCard, _pictureCard, _shapeCard })
            if (card is not null) card.Expanded = card == open;
    }

    private void UpdateElementCommands()
    {
        var chosen = SelectedIndices(_arrangement);
        foreach (var c in _elementCommands) c.Enabled = chosen.Count > 0;
        foreach (var c in _groupCommands) c.Enabled = chosen.Count >= 2;
        foreach (var c in _ungroupCommands) c.Enabled = chosen.Any(i => _arrangement.Elements[i].Group != 0);
        bool spread = chosen.Count >= 3 && ChosenThings(_arrangement).Count >= 3;
        foreach (var c in _distributeCommands) c.Enabled = spread;
        UpdateFormatTab();
    }

    /// <summary>Insert's commands, for the menu and the toolbar (each needs items of its own).</summary>
    private ToolStripItem[] InsertItems()
    {
        ToolStripMenuItem Item(string text, IconGlyph icon, Action action) => new(text, _icons.Glyph(icon), (_, _) => action());
        return [
            Item(Strings.InsertText, Icons.TextSection, InsertText),
            Item(Strings.InsertCode, Icons.QrCode, InsertCode),
            Item(Strings.InsertPicture, Icons.ImageAdd, () => { if (PickPictureFile() is string data) InsertPicture(data, dither: true); }),
            Item(Strings.InsertMotif, Icons.Sparkle, () => { if (PickMotif() is string data) InsertPicture(data, dither: false); }),
            new ToolStripSeparator(),
            Item(Strings.InsertLine, Icons.Line, () => InsertShape(ShapeKind.Line)),
            Item(Strings.InsertRectangle, Icons.Rectangle, () => InsertShape(ShapeKind.Rectangle)),
            Item(Strings.InsertEllipse, Icons.Ellipse, () => InsertShape(ShapeKind.Ellipse)),
            .. MoreShapeItems(),
        ];
    }

    /// <summary>Menu items inserting the shapes past the first three: triangle, diamond, star, arrow.</summary>
    private ToolStripItem[] MoreShapeItems() =>
    [
        .. ShapeChoices.Skip(3).Select(c =>
            (ToolStripItem)new ToolStripMenuItem(c.Name, _icons.Glyph(ShapeIcon(c.Kind)), (_, _) => InsertShape(c.Kind))),
    ];

    private SizeF LabelSizeMm => new((float)_widthMm.Value, (float)_heightMm.Value);
    private float ShortSideMm => Math.Min(LabelSizeMm.Width, LabelSizeMm.Height);

    private void InsertText()
    {
        InsertElement(new TextElement { Text = Strings.NewText }, new SizeF(LabelSizeMm.Width * 0.6f, LabelSizeMm.Height * 0.3f));
        _text.Focus();
        _text.SelectAll(); // typing replaces the placeholder word
    }

    private void InsertCode()
    {
        InsertElement(new CodeElement(), new SizeF(ShortSideMm * 0.5f, ShortSideMm * 0.5f));
        _codeData.Focus();
    }

    private void InsertPicture(string data, bool dither)
    {
        var image = PictureCache.Get(data);
        if (image is null) return;
        float side = ShortSideMm * 0.5f, scale = side / Math.Max(image.Width, image.Height);
        InsertElement(new PictureElement { Picture = data, Dither = dither }, new SizeF(image.Width * scale, image.Height * scale));
    }

    private void InsertShape(ShapeKind kind)
    {
        var size = kind switch
        {
            ShapeKind.Line => new SizeF(LabelSizeMm.Width * 0.6f, 2f), // a box tall enough to grab
            ShapeKind.Rectangle => new SizeF(LabelSizeMm.Width * 0.6f, LabelSizeMm.Height * 0.5f),
            ShapeKind.Arrow => new SizeF(ShortSideMm * 0.7f, ShortSideMm * 0.4f),
            _ => new SizeF(ShortSideMm * 0.5f, ShortSideMm * 0.5f),
        };
        // A star or arrow outline is thin at its points: these start filled, as they are mostly used.
        InsertElement(new ShapeElement { Shape = kind, Filled = kind is ShapeKind.Star or ShapeKind.Arrow }, size);
    }

    /// <summary>
    /// Puts <paramref name="element"/> on top, <paramref name="size"/> mm, in the middle of the label (a little
    /// down and right of one already there), and chooses it.
    /// </summary>
    private void InsertElement(LabelElement element, SizeF size)
    {
        var doc = CurrentDocument() with { AutoArrange = false };
        var label = LabelSizeMm;
        float x = (label.Width - size.Width) / 2, y = (label.Height - size.Height) / 2;
        while (doc.Elements.Any(e => Math.Abs((float)e.X - x) < 0.5f && Math.Abs((float)e.Y - y) < 0.5f)
               && x + size.Width + 2 <= label.Width && y + size.Height + 2 <= label.Height)
        {
            x += 2;
            y += 2;
        }
        AddAndSelect(doc, element.Placed(new RectangleF(x, y, size.Width, size.Height), 0));
        // What was just put on the label is what is worked on next: its Format tab comes forward.
        if (_formatPage is not null) _ribbon?.Show(_formatPage);
    }

    private void AddAndSelect(LabelDocument doc, LabelElement element)
    {
        doc = doc with { Elements = new ElementList([.. doc.Elements, element]) };
        // The cards are filled from the new element even when its number is the one they edited before
        // (the first code on a label without one): otherwise the empty card would take it away again.
        var key = KeyOf(doc, doc.Elements.Count - 1);
        _editing = EditingFor(key.Kind, key.Nth);
        RefillCards(doc);
        SelectElement(key);
        UpdateArrangeCommands();
        UpdatePreview();
        UpdateTitle();
    }
}
