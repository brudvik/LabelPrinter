namespace LabelPrinter;

/// <summary>
/// The ribbon at the top of the window, as in Office: the File menu, then the tabs Home (undo, font,
/// alignment, the chosen element, printing), Insert (texts, codes, pictures, shapes, fields), Design (the
/// label, arranging), Printer and View (MainForm.RibbonPages.cs), and the helpers that make its buttons.
/// </summary>
public sealed partial class MainForm
{
    private Ribbon? _ribbon;

    private KeyTips? _keyTips;

    private Ribbon BuildRibbon()
    {
        var ribbon = new Ribbon(Font, IconSize);
        _ribbon = ribbon;
        ribbon.AddMenu(BuildFileMenu());
        BuildHomePage(ribbon.AddPage(Strings.TabHome));
        BuildInsertPage(ribbon.AddPage(Strings.TabInsert));
        BuildDesignPage(ribbon.AddPage(Strings.TabDesign));
        BuildPrinterPage(ribbon.AddPage(Strings.TabPrinter));
        BuildJobsPage(ribbon.AddPage(Strings.TabJobs));
        BuildViewPage(ribbon.AddPage(Strings.TabView));
        BuildFormatPage(ribbon);
        return ribbon;
    }

    /// <summary>A small button: its icon, the name as a tooltip (and beside the icon when <paramref name="withText"/>).</summary>
    private ToolStripButton SmallButton(string text, IconGlyph glyph, Action click, bool withText = false)
    {
        var b = new ToolStripButton(text, _icons.Glyph(glyph))
        {
            DisplayStyle = withText ? ToolStripItemDisplayStyle.ImageAndText : ToolStripItemDisplayStyle.Image, ToolTipText = text,
        };
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>A big button: a larger icon over its name, for a group's main commands.</summary>
    private ToolStripButton BigButton(string text, IconGlyph glyph, Action click, string? tip = null)
    {
        var b = new ToolStripButton(text, Icons.Render(glyph, BigIconPx, Theme.Text))
        {
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText, TextImageRelation = TextImageRelation.ImageAboveText,
            ImageScaling = ToolStripItemImageScaling.None, ToolTipText = tip ?? text,
            Padding = new Padding(Px(4), 0, Px(4), 0),
        };
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>A big button that opens a menu of <paramref name="items"/>.</summary>
    private ToolStripDropDownButton BigMenu(string text, IconGlyph glyph, ToolStripItem[] items, string? tip = null)
    {
        var b = new ToolStripDropDownButton(text, Icons.Render(glyph, BigIconPx, Theme.Text))
        {
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText, TextImageRelation = TextImageRelation.ImageAboveText,
            ImageScaling = ToolStripItemImageScaling.None, ToolTipText = tip ?? text, ShowDropDownArrow = false,
            Padding = new Padding(Px(4), 0, Px(4), 0),
        };
        b.DropDown.Font = Font;
        b.DropDownItems.AddRange(items);
        return b;
    }

    /// <summary>A small button with its name that opens a menu of <paramref name="items"/>.</summary>
    private ToolStripDropDownButton SmallMenu(string text, IconGlyph glyph, ToolStripItem[] items)
    {
        var b = new ToolStripDropDownButton(text, _icons.Glyph(glyph)) { DisplayStyle = ToolStripItemDisplayStyle.ImageAndText, ToolTipText = text };
        b.DropDown.Font = Font;
        b.DropDownItems.AddRange(items);
        return b;
    }

    private int BigIconPx => (int)Math.Round(_iconPx * 1.5);

    /// <summary>
    /// The main action, filled with the accent colour (see ModernRenderer.AccentTag); <paramref name="big"/>:
    /// a large icon over the name, first on the Home tab. Each call makes another.
    /// </summary>
    private ToolStripButton PrintButton(bool big = false)
    {
        var print = new ToolStripButton(Strings.Print, Icons.Render(Icons.Print, big ? BigIconPx : _iconPx, Theme.OnAccent))
        {
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText, Font = Theme.HeadingFont(9f),
            ToolTipText = Strings.PrintTip + " (Ctrl+P)", Tag = ModernRenderer.AccentTag,
            Padding = big ? new Padding(Px(14), Px(4), Px(14), Px(4)) : new Padding(Px(8), Px(5), Px(10), Px(5)),
            Margin = new Padding(Px(4), 1, Px(4), 1),
        };
        if (big)
        {
            print.TextImageRelation = TextImageRelation.ImageAboveText;
            print.ImageScaling = ToolStripItemImageScaling.None;
        }
        print.Click += async (_, _) => await PrintClicked();
        _printButtons.Add(print);
        _printCommands.Add(print);
        return print;
    }

    private readonly List<ToolStripButton> _printButtons = [];

    private void BuildHomePage(RibbonPage page)
    {
        // Printing is what the app is for: first, and the largest button.
        var preview = SmallButton(Strings.PreviewTip, Icons.Preview, async () => await PreviewClicked());
        _printCommands.Add(preview);
        // Printing from a list: one label per row, the list opened, built and chosen from in the list window.
        var list = BigButton(Strings.ListPrintFrom, Icons.Table, () => _ = OpenListWindow(), Strings.ListPrintFromTip);
        page.AddGroup(Strings.GroupPrint, PrintButton(big: true), list, preview,
            new ToolStripLabel(Strings.Copies), Host(_copies, 50, Strings.CopiesTip));

        var (cut, copy, paste) = ClipboardItems(menu: false);
        page.AddGroup(Strings.GroupClipboard, paste, cut, copy);

        var undo = SmallButton(Strings.UndoTip, Icons.Undo, UndoClicked);
        var redo = SmallButton(Strings.RedoTip, Icons.Redo, RedoClicked);
        _undoCommands.Add(undo);
        _redoCommands.Add(redo);
        Shortcut(Keys.Control | Keys.Z, undo);
        Shortcut(Keys.Control | Keys.Y, redo);
        Shortcut(Keys.Control | Keys.Shift | Keys.Z, redo); // as in many programs
        page.AddGroup(Strings.GroupUndo, undo, redo);

        Shortcut(Keys.Control | Keys.B, _bold.Button);
        Shortcut(Keys.Control | Keys.I, _italic.Button);
        Shortcut(Keys.Control | Keys.U, _underline.Button);
        _bold.Button.ToolTipText = $"{Strings.Bold} (Ctrl+B)";
        _italic.Button.ToolTipText = $"{Strings.Italic} (Ctrl+I)";
        _underline.Button.ToolTipText = $"{Strings.Underline} (Ctrl+U)";
        page.AddGroup(Strings.GroupFont, new ToolStripLabel(_icons.Glyph(Icons.FontGlyph)) { ToolTipText = Strings.Font },
            _font, Host(_fontSize, 50, Strings.FontSizeTip), _bold.Button, _italic.Button, _underline.Button, _autoFit.Button);
        page.AddGroup(Strings.GroupAlignment, [.. _hAlign.Buttons, new ToolStripSeparator(), .. _vAlign.Buttons]);

        var duplicate = SmallButton(Strings.MenuDuplicate + " (Ctrl+D)", Icons.Copy, DuplicateSelected);
        var delete = SmallButton(Strings.MenuDeleteElement + " (Del)", Icons.Delete, DeleteSelected);
        Shortcut(Keys.Control | Keys.D, duplicate);
        _elementCommands.AddRange([duplicate, delete]);
        page.AddGroup(Strings.GroupElement, duplicate, delete,
            SmallButton(Strings.MenuSelectAll + " (Ctrl+A)", Icons.Checkmark, () => { SelectAll(); _preview.Focus(); }));

    }

    private void BuildInsertPage(RibbonPage page)
    {
        page.AddGroup(Strings.GroupContent,
            BigButton(Strings.InsertText, Icons.TextSection, InsertText),
            BigButton(Strings.CodeHeader, Icons.QrCode, InsertCode, Strings.InsertCode),
            BigButton(Strings.PictureHeader, Icons.ImageAdd, () => { if (PickPictureFile() is string data) InsertPicture(data, dither: true); },
                Strings.InsertPicture.TrimEnd('.', '…')),
            BigButton(Strings.MotifShort, Icons.Sparkle, () => { if (PickMotif() is string data) InsertPicture(data, dither: false); },
                Strings.InsertMotif.TrimEnd('.', '…')));
        page.AddGroup(Strings.GroupShapes,
            BigButton(Strings.InsertLine, Icons.Line, () => InsertShape(ShapeKind.Line)),
            BigButton(Strings.InsertRectangle, Icons.Rectangle, () => InsertShape(ShapeKind.Rectangle)),
            BigButton(Strings.InsertEllipse, Icons.Ellipse, () => InsertShape(ShapeKind.Ellipse)),
            BigMenu(Strings.MoreShapes, Icons.Star, MoreShapeItems()));
        var variables = BuildVariablesButton();
        variables.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText;
        variables.TextImageRelation = TextImageRelation.ImageAboveText;
        variables.Image = Icons.Render(Icons.Braces, BigIconPx, Theme.Text);
        variables.ImageScaling = ToolStripItemImageScaling.None;
        variables.ShowDropDownArrow = false;
        page.AddGroup(Strings.GroupFields, variables);
    }
}
