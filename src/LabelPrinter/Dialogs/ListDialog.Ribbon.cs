namespace LabelPrinter;

/// <summary>
/// The list window's ribbon and status bar, made as the main window's are (see <see cref="Ribbon"/>): one tab
/// with the groups Print (first, as in the main window, with where each row's copies come from), List, Rows,
/// Columns and Choose, big buttons with an
/// icon over a short name (the full name as a tooltip), and the search box at the right of the tab row, where
/// Office has it; at the bottom the list's file, what is ticked, and what has changed.
/// </summary>
public sealed partial class ListDialog
{
    private readonly ToolStripStatusLabel _fileLabel = new() { BackColor = Theme.Surface };
    private readonly ToolStripStatusLabel _summary = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft, BackColor = Theme.Surface };
    private readonly ToolStripStatusLabel _changes = new() { ForeColor = Theme.TextSecondary, BackColor = Theme.Surface };
    private readonly ToolStripSeparator _changesSeparator = new();
    private readonly TextBox _search = new() { PlaceholderText = Strings.ListSearch, BorderStyle = BorderStyle.None };
    private ToolStripButton _print = null!, _preview = null!, _saveTool = null!;
    private readonly ToolStripSearchDropDown _copiesBox = new(150, Strings.ListCopiesTip);
    private string? _copiesColumn;   // the column the copies come from, as last chosen (kept by name while columns change)
    private bool _fillingCopies;

    /// <summary>Icons as the main window has them: 16 pixels at 100 %, half as big again on big buttons.</summary>
    private int IconPx => S(16);

    private Ribbon BuildRibbon()
    {
        var ribbon = new Ribbon(Font, new Size(IconPx, IconPx));
        var page = ribbon.AddPage(Strings.ListTitle);
        _preview = Big(Strings.ListPreview, Strings.ListPreview, Icons.Preview, ShowPreview);
        _copiesBox.Fit(Font, DeviceDpi / 96f, Theme.TextScale);
        _copiesBox.DropDown.SelectedIndexChanged += (_, _) =>
        {
            if (_fillingCopies) return;
            _copiesColumn = _copiesBox.SelectedIndex > 0 ? _copiesBox.DropDown.SelectedItem as string : null;
            UpdateSummary();
        };
        page.AddGroup(Strings.GroupPrint, PrintButton(), _preview,
            Big(Strings.ListApply, Strings.ListApplyTip, Icons.Checkmark, () => Finish(DialogResult.OK)),
            new ToolStripLabel(Strings.ListCopiesFrom) { ToolTipText = Strings.ListCopiesTip }, _copiesBox);
        var remove = Big(Strings.ListRemove, Strings.ListRemoveTip, Icons.Delete, () => Finish(DialogResult.Abort));
        remove.Visible = _onLabel; // only the label's own list can be taken off it
        _saveTool = Big(Strings.ListSave, Strings.ListSave, Icons.Save, () => Save(saveAs: false));
        page.AddGroup(Strings.ListGroupFile,
            Big(Strings.ListNewShort, Strings.ListNew, Icons.NewDoc, NewList), Big(Strings.ListOpenShort, Strings.ListOpen, Icons.Open, OpenOther),
            _saveTool, Big(Strings.ListSaveAs, Strings.ListSaveAs, Icons.SaveAs, () => Save(saveAs: true)),
            remove);
        page.AddGroup(Strings.ListGroupRows,
            Big(Strings.ListAddRow, Strings.ListAddRow, Icons.RowAdd, AddRow),
            Big(Strings.ListDeleteShort, Strings.ListDeleteRows, Icons.RowDelete, DeleteRows),
            Big(Strings.ListUpShort, Strings.ListMoveUp, Icons.ArrowUp, () => MoveRow(-1)),
            Big(Strings.ListDownShort, Strings.ListMoveDown, Icons.ArrowDown, () => MoveRow(+1)));
        page.AddGroup(Strings.ListGroupColumns,
            Big(Strings.ListAddColumnShort, Strings.ListAddColumn, Icons.ColumnAdd, AddColumn),
            Big(Strings.ListRenameShort, Strings.ListRenameColumn, Icons.Rename, RenameColumn),
            Big(Strings.ListDeleteShort, Strings.ListDeleteColumn, Icons.ColumnDelete, DeleteColumn));
        page.AddGroup(Strings.ListGroupChoose,
            Big(Strings.ListAllShort, Strings.ChooseAll, Icons.Checkmark, () => TickShown(true)),
            Big(Strings.ListNoneShort, Strings.ChooseNone, Icons.Clear, () => TickShown(false)));

        var field = new FieldFrame(_search) { Margin = Padding.Empty };
        _search.TextChanged += (_, _) => ApplySearch();
        ribbon.Tabs.Items.Add(new ToolStripControlHost(field)
        {
            Alignment = ToolStripItemAlignment.Right, AutoSize = false, Size = new Size(S(240), field.Height),
            Margin = new Padding(0, S(2), S(Ribbon.SideGap), S(2)), ToolTipText = Strings.ListSearch,
        });
        return ribbon;
    }

    /// <summary>
    /// Fills the copies choice with the Copies field and the list's columns as they are now, keeping the chosen
    /// column (by name) if it is still there.
    /// </summary>
    private void FillCopiesChoice()
    {
        _fillingCopies = true;
        try
        {
            var columns = Columns;
            _copiesBox.Items.Clear();
            _copiesBox.Items.Add(Strings.DataCopiesSame);
            _copiesBox.Items.AddRange(columns);
            _copiesBox.SelectedIndex = columns.FindIndex(c => c.Equals(_copiesColumn, StringComparison.OrdinalIgnoreCase)) + 1;
        }
        finally { _fillingCopies = false; }
    }

    /// <summary>A big button: a larger icon over its short name, the full name as its tooltip.</summary>
    private ToolStripButton Big(string text, string tip, IconGlyph glyph, Action click)
    {
        var b = new ToolStripButton(text, Icons.Render(glyph, IconPx * 3 / 2, Theme.Text))
        {
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText, TextImageRelation = TextImageRelation.ImageAboveText,
            ImageScaling = ToolStripItemImageScaling.None, ToolTipText = tip, Padding = new Padding(S(4), 0, S(4), 0),
        };
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Print, as the main window's: filled with the accent colour, the number of labels in its name.</summary>
    private ToolStripButton PrintButton()
    {
        _print = new ToolStripButton(Strings.Print, Icons.Render(Icons.Print, IconPx * 3 / 2, Theme.OnAccent))
        {
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText, TextImageRelation = TextImageRelation.ImageAboveText,
            ImageScaling = ToolStripItemImageScaling.None, Font = Theme.HeadingFont(9f), ToolTipText = Strings.PrintTip,
            Tag = ModernRenderer.AccentTag, Padding = new Padding(S(14), S(4), S(14), S(4)), Margin = new Padding(S(4), 1, S(4), 1),
        };
        _print.Click += (_, _) => Finish(DialogResult.Yes);
        return _print;
    }

    /// <summary>The status bar: the list's file (with * while changed), rows and labels ticked, and changes.</summary>
    private StatusStrip BuildStatusBar()
    {
        var strip = new StatusStrip
        {
            SizingGrip = false, Font = Font, BackColor = Theme.Surface, Dock = DockStyle.Bottom,
            // A status bar uses its own system renderer unless told otherwise (in dark mode as well): use the app's.
            RenderMode = ToolStripRenderMode.ManagerRenderMode, Padding = new Padding(S(10), S(2), S(10), S(2)), ShowItemToolTips = true,
        };
        _fileLabel.Font = new Font(Font, FontStyle.Bold);
        strip.Items.AddRange([_fileLabel, new ToolStripSeparator(), _summary, _changesSeparator, _changes]);
        return strip;
    }
}
