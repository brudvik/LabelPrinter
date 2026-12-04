using System.Drawing.Text;

namespace LabelPrinter;

/// <summary>
/// Fonts and label sizes for the lists, and the settings saved between sessions: what was chosen last
/// time, the window's place and size.
/// </summary>
public sealed partial class MainForm
{
    private sealed record SizeChoice(string Name, float WidthMm, float HeightMm)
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

    private void LoadSizes()
    {
        // The print head is 48 mm wide, so a 50 mm label gets 48 mm of print.
        _size.Items.Add(new SizeChoice("40 × 30 mm", 40, 30));
        _size.Items.Add(new SizeChoice("50 × 30 mm", 48, 30));
        _size.Items.Add(new SizeChoice("50 × 70 mm", 48, 70));
        _size.Items.Add(new SizeChoice(Strings.SizeCustom, 0, 0));
    }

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
        s.Printer = _printer.SelectedItem switch
        {
            BluetoothChoice b => b.Key,
            _ when _printer.SelectedIndex == 0 => DirectUsbKey,
            string windowsPrinter => windowsPrinter,
            _ => DirectUsbKey,
        };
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
