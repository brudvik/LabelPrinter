using System.Drawing.Text;

namespace LabelPrinter;

/// <summary>
/// Fonts and label sizes for the lists, and the settings saved between sessions: what was chosen last
/// time, the window's place and size.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>A size in the size list: one sold for the printer, one the user saved, or "Custom" (no measurements).</summary>
    private sealed record SizeChoice(string Name, float WidthMm, float HeightMm, bool Saved = false)
    {
        public bool IsCustom => WidthMm <= 0;
        public override string ToString() => Name;
    }

    private void LoadFonts()
    {
        using var fonts = new InstalledFontCollection();
        foreach (var f in fonts.Families)
            _font.Items.Add(f.Name);
        // The open list shows each font's name next to a sample in that font.
        _font.DropDown.DropDownWidth = 340;
        _font.DropDown.SampleFont = name => new Font((string)name, 11f);
    }

    /// <summary>
    /// The label sizes sold for <paramref name="model"/> (the M110 at first), the user's own that fit it, then "Custom". Each is as wide as
    /// it prints: a 50 mm label on the M110's 48 mm head gets 48 mm. The size chosen stays chosen if the new
    /// list has it, otherwise the label keeps its measurements as a custom size.
    /// </summary>
    private void LoadSizes(PrinterModel? model = null)
    {
        model ??= PrinterModel.M110;
        string? chosen = _size.SelectedItem is SizeChoice c ? SizeKey(c) : null;
        _size.Items.Clear();
        foreach (var stock in model.Stock)
            _size.Items.Add(new SizeChoice(stock.Name, model.PrintWidthMm(stock.WidthMm), stock.HeightMm));
        foreach (var saved in SavedSizeChoices(model))
            _size.Items.Add(saved);
        _size.Items.Add(new SizeChoice(Strings.SizeCustom, 0, 0));
        if (chosen is not null)
            _size.SelectedItem = _size.Items.Cast<SizeChoice>().FirstOrDefault(c => SizeKey(c) == chosen) ?? CustomSizeChoice;
    }

    /// <summary>"Custom", last in the size list.</summary>
    private SizeChoice CustomSizeChoice => _size.Items.Cast<SizeChoice>().Last(c => c.IsCustom);

    private void ApplySettings()
    {
        var s = _settings;

        // Direct USB (index 0) is the default. The M110S through its Windows driver also starts as direct,
        // since both send the same; only another Windows printer is kept as chosen.
        bool keepWindowsPrinter = s.Printer is not (null or DirectUsbKey)
            && !s.Printer.Contains("M110", StringComparison.OrdinalIgnoreCase);
        int p = s.Printer?.StartsWith(BluetoothKeyPrefix, StringComparison.Ordinal) == true
            ? _printer.Items.FindIndex(i => i is BluetoothChoice b && b.Key == s.Printer)
            : keepWindowsPrinter ? _printer.Items.IndexOf(s.Printer!) : 0;
        _printer.SelectedIndex = Math.Max(0, p);
        ApplyPrinterModel(); // the sizes and widest label for this printer, before the label is shown

        _offsetX.Value = Clamp(s.LabelOffsetMm, _offsetX);
        _density.Value = Clamp(s.Density, _density);
        _density.Enabled = PrintsDirect;
        _showDots.Checked = s.ShowDots;
        _snapGrid.Checked = s.SnapToGrid;
        _showRulers.Checked = s.ShowRulers;
        LayersPanelHeight = s.LayersPanelHeight;

        if (s.WindowBounds is [int x, int y, int w, int h]
            && new Rectangle(x, y, w, h) is var b
            && SystemInformation.VirtualScreen.IntersectsWith(b) && w >= MinimumSize.Width)
        {
            StartPosition = FormStartPosition.Manual;
            Bounds = b;
        }
        if (s.WindowMaximized) WindowState = FormWindowState.Maximized;
        // At least wide enough for the column's buttons and texts at the current text size.
        _split.SplitterDistance = Math.Clamp(Math.Max(s.SplitterDistance, Tx(240)), Px(180), Math.Max(Px(600), Tx(600)));

        // The label from last time, still tied to its file if it had one.
        // An untouched sample text is replaced by the sample in the current language.
        var session = s.Session ?? new LabelDocument().WithMain(new TextElement { Text = Strings.SampleText }, null, null);
        if (session.MainText is { } sample && Localization.IsSampleText(sample.Text))
            session = session.WithMain(sample with { Text = Strings.SampleText }, session.MainCode, session.MainPicture);
        ApplyDocument(session, s.CurrentFile);

        if (s.CurrentFile is string file && File.Exists(file))
        {
            _currentFile = file;
            try { _savedDocument = LabelDocument.Load(file); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { _savedDocument = null; }
        }
        LoadTabs(s);
    }

    private void SaveSettings()
    {
        var s = _settings;
        s.Printer = PrinterKey;
        s.ShowDots = _showDots.Checked;
        s.SnapToGrid = _snapGrid.Checked;
        s.ShowRulers = _showRulers.Checked;
        s.LayersPanelHeight = LayersPanelHeight;
        s.LabelOffsetMm = _offsetX.Value;
        s.Density = (int)_density.Value;
        s.Session = _discardOnClose && _savedDocument is not null ? _savedDocument : CurrentDocument();
        s.CurrentFile = _currentFile;
        SaveTabs(s);
        s.SplitterDistance = _split.SplitterDistance;
        s.WindowMaximized = WindowState == FormWindowState.Maximized;
        var wb = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        s.WindowBounds = [wb.X, wb.Y, wb.Width, wb.Height];
        s.Save();
    }

    private static decimal Clamp(decimal value, NumberBox n) => Math.Clamp(value, n.Minimum, n.Maximum);

    /// <summary>How a size choice is stored: preset name, or "custom" whatever the language.</summary>
    private static string SizeKey(SizeChoice c) => c.IsCustom ? LabelDocument.CustomSize : c.Name;
}
