namespace LabelPrinter;

/// <summary>
/// The File menu (with recent files), the language and appearance choices the View tab offers, and About.
/// </summary>
public sealed partial class MainForm
{
    private readonly ToolStripMenuItem _recentMenu = new();

    /// <summary>File, first in the ribbon's tab row: new, open, save, recent files, printing, exit.</summary>
    private ToolStripMenuItem BuildFileMenu()
    {
        var file = new ToolStripMenuItem(Strings.MenuFile);
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuNewLabel, _icons.Glyph(Icons.NewDoc), (_, _) => NewLabel())
            { ShortcutKeys = Keys.Control | Keys.N });
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuOpen, _icons.Glyph(Icons.Open), (_, _) => OpenLabel())
            { ShortcutKeys = Keys.Control | Keys.O });
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.ListOpen, _icons.Glyph(Icons.Table), (_, _) => OpenDataFile()));
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuCloseLabel, _icons.Glyph(Icons.Clear), (_, _) => CloseActiveSlot())
            { ShortcutKeys = Keys.Control | Keys.W });
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuSave, _icons.Glyph(Icons.Save), (_, _) => Save())
            { ShortcutKeys = Keys.Control | Keys.S });
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuSaveAs, _icons.Glyph(Icons.SaveAs), (_, _) => SaveAs())
            { ShortcutKeys = Keys.Control | Keys.Shift | Keys.S });
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuSaveAsTemplate, _icons.Glyph(Icons.Tag), (_, _) => SaveAsTemplate()));
        file.DropDownItems.AddRange(ExportItems());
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
        var reprintItem = new ToolStripMenuItem(Strings.MenuReprint, _icons.Glyph(Icons.Reprint), async (_, _) => await ReprintClicked());
        _printCommands.AddRange([printItem, previewItem, reprintItem, calibrateItem]);
        file.DropDownItems.Add(printItem);
        file.DropDownItems.Add(previewItem);
        file.DropDownItems.Add(reprintItem);
        file.DropDownItems.Add(calibrateItem);
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(new ToolStripMenuItem(Strings.MenuExit, _icons.Glyph(Icons.Exit), (_, _) => ExitApp())); // ends, even when closing the window would hide it
        return file;
    }

    /// <summary>View › Language: Windows' language, or a fixed one. Picking one reopens the window.</summary>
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

    /// <summary>View › Appearance: as Windows, light or dark. Picking one reopens the window.</summary>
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
            item.Click += (_, _) => OpenFile(path);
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
        string text = string.Format(Strings.AboutText, fw, @"%APPDATA%\LabelPrinter\settings.json", version);
        // The author goes right under the name and version, the first line of the text.
        int firstLine = text.IndexOf('\n');
        string author = string.Format(Strings.AboutMadeBy, AppAuthor.Name, AppAuthor.Contact);
        text = firstLine < 0 ? text + "\n" + author : text[..(firstLine + 1)] + author + "\n" + text[(firstLine + 1)..];
        MessageDialog.Info(this, text, Strings.MenuAbout.Replace("&", ""));
    }
}
