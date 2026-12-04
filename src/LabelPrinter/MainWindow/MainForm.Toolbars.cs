namespace LabelPrinter;

/// <summary>
/// The ribbon's fields (printer, size, copies, font, margin …), the printer settings and variables
/// drop-downs, and the helpers that put a field on a toolbar.
/// </summary>
public sealed partial class MainForm
{
    // The printer and label toolbar
    private readonly ToolStripSearchDropDown _printer = new(225, Strings.Printer); // room for "Phomemo M110 – direkte via USB"
    private readonly ToolStripSearchDropDown _size = new(120, Strings.FormatTip);
    private readonly NumberBox _widthMm = Num(10, 48, 40, 1);
    private readonly NumberBox _heightMm = Num(10, 300, 30, 1);
    private readonly NumberBox _copies = Num(1, 100, 1, 0);

    /// <summary>The number {counter} has on the first label printed; enabled only when the label uses a counter.</summary>
    private readonly NumberBox _counterStart = Num(0, 999999, 1, 0);
    private readonly NumberBox _offsetX = Num(-10, 10, 0, 1);

    /// <summary>Print darkness for direct USB; disabled while a Windows driver prints (it has its own).</summary>
    private readonly NumberBox _density = Num(DirectPrinter.MinDensity, DirectPrinter.MaxDensity, DirectPrinter.DefaultDensity, 0);
    private readonly List<ToolStripItem> _customSizeItems = [];
    private ToolStripDropDownButton? _printerSettingsButton;   // offset, darkness and calibration

    // The text toolbar
    private readonly ToolStripSearchDropDown _font = new(160, Strings.Font);
    private readonly NumberBox _fontSize = Num(4, 200, 14, 0);
    private readonly NumberBox _padding = Num(0, 10, 1.5m, 1);
    private readonly Toggle _autoFit, _bold, _italic, _underline, _border, _rotate, _invert, _showDots, _textOnBlack;
    private readonly Choice _hAlign, _vAlign;

    /// <summary>The fields that show only for a size of the user's own: width and height, and saving them as a size.</summary>
    private void BuildCustomSizeItems() => _customSizeItems.AddRange([
        new ToolStripLabel(Strings.WidthShort), Host(_widthMm, 56, Strings.WidthTip),
        new ToolStripLabel(Strings.HeightShort), Host(_heightMm, 56, Strings.HeightTip),
        new ToolStripLabel("mm"),
        .. BuildSavedSizeButtons(),
    ]);

    /// <summary>
    /// The gear button by the printer list: the settings that are set once per printer and roll (offset,
    /// darkness) and the calibration label, in a drop-down panel instead of taking toolbar room all the time.
    /// </summary>
    private ToolStripDropDownButton BuildPrinterSettingsButton()
    {
        var button = new ToolStripDropDownButton(Strings.PrinterSettings, _icons.Glyph(Icons.Settings))
        {
            DisplayStyle = ToolStripItemDisplayStyle.Image, ToolTipText = Strings.PrinterSettings,
        };
        _printerSettingsButton = button;
        var menu = new ToolStripDropDownMenu { ShowImageMargin = true, ImageScalingSize = IconSize, Font = Font };

        // Offset and darkness as label / field rows; the panel follows the font, so large text fits.
        var grid = new TableLayoutPanel
        {
            AutoSize = true, ColumnCount = 2, BackColor = Theme.Flyout,
            Padding = new Padding(Px(2), Px(10), Px(12), Px(6)), Margin = Padding.Empty, // left: in line with the menu text below
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        void Row(string label, string hint, NumberBox field)
        {
            var name = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.Text, Margin = new Padding(0, Px(4), Px(16), Px(4)) };
            field.Width = Tx(64);
            field.Margin = new Padding(0, Px(4), 0, Px(4));
            var tips = new ToolTip();
            tips.SetToolTip(name, hint);
            tips.SetToolTip(field, hint);
            grid.Controls.Add(name);
            grid.Controls.Add(field);
        }
        Row(Strings.OffsetMm, Strings.OffsetTip, _offsetX);
        Row(Strings.Density, Strings.DensityTip, _density);
        menu.Items.Add(new ToolStripControlHost(grid) { AutoSize = true, Margin = Padding.Empty, Padding = Padding.Empty });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(BuildModelMenu());

        var calibrate = new ToolStripMenuItem(Strings.MenuPrintCalibration, _icons.Glyph(Icons.Ruler), async (_, _) => await CalibrateClicked())
        {
            ToolTipText = Strings.CalibrationTip,
        };
        _printCommands.Add(calibrate);
        menu.Items.Add(calibrate);
        button.DropDown = menu;
        return button;
    }

    /// <summary>
    /// The "{ }" button: inserts a variable where the cursor is, in the text or the code field
    /// (whichever was used last). The names are English in every language; the descriptions are translated.
    /// </summary>
    private ToolStripDropDownButton BuildVariablesButton()
    {
        var button = new ToolStripDropDownButton(Strings.Variables, _icons.Glyph(Icons.Braces))
        {
            DisplayStyle = ToolStripItemDisplayStyle.Image, ToolTipText = Strings.VariablesTip,
        };
        button.DropDown.Font = Font;
        const string date = LabelVariables.Date, time = LabelVariables.Time, counter = LabelVariables.Counter, week = LabelVariables.Week;

        foreach (var (name, token) in new[]
                 {
                     (Strings.VarToday, $"{{{date}}}"),
                     (Strings.VarInDays, $"{{{date}+14}}"),
                     (Strings.VarInMonth, $"{{{date}+1m}}"),
                     (Strings.VarDayMonth, $"{{{date}:dd.MM}}"),
                     (Strings.VarMonthYear, $"{{{date}:MMMM yyyy}}"),
                     (Strings.VarWeek, $"{{{week}}}"),
                     (Strings.VarTime, $"{{{time}}}"),
                     (Strings.VarCounter, $"{{{counter}}}"),
                     (Strings.VarCounter3, $"{{{counter}:000}}"),
                     (Strings.VarCounterPrefix, $"A-{{{counter}:0000}}"),
                 })
        {
            // The token shows at the right, where menus show shortcut keys.
            var item = new ToolStripMenuItem(name) { ShortcutKeyDisplayString = token };
            item.Click += (_, _) => InsertVariable(token);
            button.DropDownItems.Add(item);
        }
        button.DropDownItems.Add(new ToolStripSeparator());
        button.DropDownItems.Add(new ToolStripMenuItem(Strings.VarHelp, _icons.Glyph(Icons.Info),
            (_, _) => MessageDialog.Info(this, Strings.VarHelpText, Strings.Variables)));

        // The open list's columns go at the top; they change with the list, so they are rebuilt on opening.
        button.DropDownOpening += (_, _) =>
        {
            foreach (var old in _columnMenuItems) button.DropDownItems.Remove(old);
            _columnMenuItems.Clear();
            if (_data is null) return;
            _columnMenuItems.Add(new ToolStripMenuItem(Strings.DataColumnsMenu) { Enabled = false });
            foreach (string column in _data.Columns)
            {
                string token = $"{{{column}}}";
                var item = new ToolStripMenuItem(column) { ShortcutKeyDisplayString = token };
                item.Click += (_, _) => InsertVariable(token);
                _columnMenuItems.Add(item);
            }
            _columnMenuItems.Add(new ToolStripSeparator());
            for (int i = 0; i < _columnMenuItems.Count; i++)
                button.DropDownItems.Insert(i, _columnMenuItems[i]);
        };
        return button;
    }

    /// <summary>Puts a variable in place of the selection in the text or code field, and returns focus there.</summary>
    private void InsertVariable(string token)
    {
        var box = _insertTarget.Enabled ? _insertTarget : _text;
        box.SelectedText = token;
        box.Focus();
    }

    /// <summary>A field on a toolbar, <paramref name="width"/> wide at 100 % (grown with scaling and text size).</summary>
    private ToolStripControlHost Host(Control control, int width, string tip)
    {
        control.Font = Font;
        control.Width = Tx(width);
        return new ToolStripControlHost(control) { AutoSize = false, Width = Tx(width), Height = control.PreferredSize.Height, ToolTipText = tip, Margin = new Padding(Px(2), 1, Px(2), 1) };
    }

    private static NumberBox Num(decimal min, decimal max, decimal value, int decimals) => new()
    {
        Minimum = min, Maximum = max, Value = value, DecimalPlaces = decimals,
        Increment = decimals == 0 ? 1 : 0.5m, TextAlign = HorizontalAlignment.Right,
    };
}
