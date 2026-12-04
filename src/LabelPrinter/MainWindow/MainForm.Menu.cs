namespace LabelPrinter;

/// <summary>
/// The menu bar: File (with recent files), Edit, Format, View (language, appearance) and Help (About).
/// </summary>
public sealed partial class MainForm
{
    private readonly ToolStripMenuItem _recentMenu = new();

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip { ImageScalingSize = IconSize, Font = Font, BackColor = Theme.Surface, Padding = new Padding(Px(4), Px(2), 0, Px(2)) };

        var file = new ToolStripMenuItem(Strings.MenuFile);
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuNewLabel, _icons.Glyph(Icons.NewDoc), (_, _) => NewLabel())
            { ShortcutKeys = Keys.Control | Keys.N });
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuOpen, _icons.Glyph(Icons.Open), (_, _) => OpenLabel())
            { ShortcutKeys = Keys.Control | Keys.O });
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuSave, _icons.Glyph(Icons.Save), (_, _) => Save())
            { ShortcutKeys = Keys.Control | Keys.S });
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuSaveAs, _icons.Glyph(Icons.SaveAs), (_, _) => SaveAs())
            { ShortcutKeys = Keys.Control | Keys.Shift | Keys.S });
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuSaveAsTemplate, _icons.Glyph(Icons.Tag), (_, _) => SaveAsTemplate()));
        _recentMenu.Text = Strings.MenuRecent;
        _recentMenu.Image = _icons.Glyph(Icons.History);
        _recentMenu.DropDown.ShowItemToolTips = true;
        file.DropDownItems.Add(_recentMenu);
        RebuildRecentMenu();
        file.DropDownItems.Add(new ToolStripSeparator());
        var printItem = new ToolStripMenuItem(Strings.MenuPrint, _icons.Glyph(Icons.Print), async (_, _) => await PrintClicked())
            { ShortcutKeys = Keys.Control | Keys.P };
        var calibrateItem = new ToolStripMenuItem(Strings.MenuPrintCalibration, _icons.Glyph(Icons.Ruler), async (_, _) => await CalibrateClicked());
        var previewItem = new ToolStripMenuItem(Strings.MenuPreview, _icons.Glyph(Icons.Preview), async (_, _) => await PreviewClicked())
            { ShortcutKeys = Keys.Control | Keys.Shift | Keys.P };
        _printCommands.AddRange([printItem, previewItem, calibrateItem]);
        file.DropDownItems.Add(printItem);
        file.DropDownItems.Add(previewItem);
        file.DropDownItems.Add(calibrateItem);
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuExit, _icons.Glyph(Icons.Exit), (_, _) => Close()));

        // Menu shortcuts are handled before the text box sees the key, so Ctrl+Z undoes the whole label
        // (not only the text box's own last edit). Ctrl+Shift+Z also redoes, as in many programs.
        var edit = new ToolStripMenuItem(Strings.MenuEdit);
        var undo = new ToolStripMenuItem(Strings.MenuUndo, _icons.Glyph(Icons.Undo), (_, _) => UndoClicked())
            { ShortcutKeys = Keys.Control | Keys.Z };
        var redo = new ToolStripMenuItem(Strings.MenuRedo, _icons.Glyph(Icons.Redo), (_, _) => RedoClicked())
            { ShortcutKeys = Keys.Control | Keys.Y };
        var redoAlt = new ToolStripMenuItem(Strings.MenuRedo, null, (_, _) => RedoClicked())
            { ShortcutKeys = Keys.Control | Keys.Shift | Keys.Z, Visible = false };
        // Ctrl+A only on the label (the label handles it): in the text box it still selects the text.
        var selectAll = new ToolStripMenuItem(Strings.MenuSelectAll, null, (_, _) => { SelectAll(); _preview.Focus(); })
            { ShortcutKeyDisplayString = "Ctrl+A" };
        edit.DropDownItems.AddRange([undo, redo, redoAlt, new ToolStripSeparator(), .. ElementEditItems(), selectAll]);

        var insert = new ToolStripMenuItem(Strings.MenuInsert);
        insert.DropDownItems.AddRange(InsertItems());
        _undoCommands.Add(undo);
        _redoCommands.AddRange([redo, redoAlt]);

        var format = new ToolStripMenuItem(Strings.MenuFormat);
        format.DropDownItems.Add(_bold.MenuItem);
        format.DropDownItems.Add(_autoFit.MenuItem);
        format.DropDownItems.Add(new ToolStripSeparator());
        format.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuHAlign, null, _hAlign.MenuItems));
        format.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuVAlign, null, _vAlign.MenuItems));
        format.DropDownItems.Add(new ToolStripSeparator());
        format.DropDownItems.Add(_border.MenuItem);
        format.DropDownItems.Add(_rotate.MenuItem);
        format.DropDownItems.Add(_invert.MenuItem);
        format.DropDownItems.Add(new ToolStripSeparator());
        format.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuOrder, _icons.Glyph(Icons.ToFront), OrderItems(shortcuts: true)));
        format.DropDownItems.AddRange(GroupItems(shortcuts: true));
        format.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuAlign, _icons.Glyph(Icons.ObjectLeft), AlignItems()));
        format.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuTurn, _icons.Glyph(Icons.Rotate), TurnItems(shortcuts: true)));
        format.DropDownItems.Add(AutoArrangeMenuItem());

        var view = new ToolStripMenuItem(Strings.MenuView);
        view.DropDownItems.AddRange(ZoomMenuItems());
        view.DropDownItems.Add(new ToolStripSeparator());
        view.DropDownItems.Add(_showDots.MenuItem);
        view.DropDownItems.Add(_snapGrid.MenuItem);
        view.DropDownItems.Add(new ToolStripSeparator());
        view.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuRefreshStatus, _icons.Glyph(Icons.Refresh), async (_, _) =>
        {
            _quietUntil = DateTime.MinValue;
            await RefreshPrinterState();
        }) { ShortcutKeys = Keys.F5 });
        view.DropDownItems.Add(new ToolStripSeparator());
        view.DropDownItems.Add(BuildLanguageMenu());
        view.DropDownItems.Add(BuildThemeMenu());

        var help = new ToolStripMenuItem(Strings.MenuHelp);
        help.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuAbout, _icons.Glyph(Icons.Info), (_, _) => ShowAbout()));

        menu.Items.AddRange([file, edit, insert, format, view, help]);
        return menu;
    }

    /// <summary>View → Language: Windows' language, or a fixed one. Picking one reopens the window.</summary>
    private ToolStripMenuItem BuildLanguageMenu()
    {
        var menu = new ToolStripMenuItem(Strings.MenuLanguage, _icons.Glyph(Icons.Language));
        var choices = new List<(string? Code, string Name)> { (null, Strings.MenuLanguageSystem) };
        choices.AddRange(Localization.Languages.Select(l => ((string?)l.Code, l.NativeName)));

        foreach (var (code, name) in choices)
        {
            var item = new ToolStripMenuItem(name) { Checked = _settings.Language == code };
            item.Click += (_, _) =>
            {
                if (_settings.Language == code) return;
                _settings.Language = code;
                ReopenWindow = true;
                Close(); // FormClosing saves everything; Program opens the window again
            };
            menu.DropDownItems.Add(item);
        }
        return menu;
    }

    /// <summary>View → Appearance: as Windows, light or dark. Picking one reopens the window.</summary>
    private ToolStripMenuItem BuildThemeMenu()
    {
        var menu = new ToolStripMenuItem(Strings.MenuTheme, _icons.Glyph(Icons.Invert));
        foreach (var (theme, name) in new (string?, string)[]
                 { (null, Strings.ThemeSystem), ("light", Strings.ThemeLight), ("dark", Strings.ThemeDark) })
        {
            var item = new ToolStripMenuItem(name) { Checked = _settings.Theme == theme };
            item.Click += (_, _) =>
            {
                if (_settings.Theme == theme) return;
                _settings.Theme = theme;
                ReopenWindow = true;
                Close();
            };
            menu.DropDownItems.Add(item);
        }
        return menu;
    }

    private void RebuildRecentMenu()
    {
        _recentMenu.DropDownItems.Clear();
        var files = _settings.RecentFiles;
        if (files.Count == 0)
        {
            _recentMenu.DropDownItems.Add(new ToolStripMenuItem(Strings.RecentEmpty) { Enabled = false });
            return;
        }
        for (int i = 0; i < files.Count; i++)
        {
            string path = files[i];
            var item = new ToolStripMenuItem($"&{i + 1}  {Path.GetFileNameWithoutExtension(path)}") { ToolTipText = path };
            item.Click += (_, _) => { if (ConfirmDiscard()) OpenFile(path); };
            _recentMenu.DropDownItems.Add(item);
        }
        _recentMenu.DropDownItems.Add(new ToolStripSeparator());
        _recentMenu.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuClearRecent, null, (_, _) =>
        {
            _settings.RecentFiles.Clear();
            RebuildRecentMenu();
        }));
    }

    private void ShowAbout()
    {
        string fw = _firmware ?? Strings.AboutFirmwareUnknown;
        string version = Application.ProductVersion.Split('+')[0]; // drop the source revision suffix
        MessageDialog.Info(this, string.Format(Strings.AboutText, fw, @"%APPDATA%\LabelPrinter\settings.json", version),
            Strings.MenuAbout.Replace("&", ""));
    }
}
