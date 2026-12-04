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
        bool chosen = IndexOf(_arrangement, _selection) >= 0;
        foreach (var c in _elementCommands) c.Enabled = chosen;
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
        ];
    }

    /// <summary>Edit's commands for the chosen element: Duplicate (Ctrl+D) and Delete (the Delete key on the label).</summary>
    private ToolStripItem[] ElementEditItems()
    {
        var duplicate = new ToolStripMenuItem(Strings.MenuDuplicate, _icons.Glyph(Icons.Copy), (_, _) => DuplicateSelected())
            { ShortcutKeys = Keys.Control | Keys.D };
        // No real shortcut: Delete must still delete letters in the text box. The label handles the key itself.
        var delete = new ToolStripMenuItem(Strings.MenuDeleteElement, _icons.Glyph(Icons.Delete), (_, _) => DeleteSelected())
            { ShortcutKeyDisplayString = "Del" };
        _elementCommands.AddRange([duplicate, delete]);
        UpdateElementCommands();
        return [duplicate, delete];
    }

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
            _ => new SizeF(ShortSideMm * 0.5f, ShortSideMm * 0.5f),
        };
        InsertElement(new ShapeElement { Shape = kind }, size);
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

    /// <summary>A copy of the chosen element, a little down and right of it, on top and chosen.</summary>
    private void DuplicateSelected()
    {
        var doc = CurrentDocument();
        int index = IndexOf(doc, _selection);
        if (index < 0) return;
        var e = doc.Elements[index];
        AddAndSelect(doc with { AutoArrange = false }, e.Placed(ElementDrag.Move(e.Bounds, new SizeF(2, 2)), (float)e.Rotation));
    }

    /// <summary>Takes the chosen element off the label; the cards then show what is left.</summary>
    private void DeleteSelected()
    {
        var doc = CurrentDocument();
        int index = IndexOf(doc, _selection);
        if (index < 0) return;
        var list = doc.Elements.ToList();
        list.RemoveAt(index);
        _selection = null;
        RefillCards((doc with { Elements = list }).Arranged());
        UpdateElementCommands();
        UpdatePreview();
        UpdateTitle();
    }
}
