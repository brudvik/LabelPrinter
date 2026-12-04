namespace LabelPrinter;

/// <summary>
/// The two toolbars: printer and label (printer, size, copies, the printer settings drop-down) and text
/// (font, size, alignment, border and the other switches), and the helpers that build toolbar fields.
/// </summary>
public sealed partial class MainForm
{
    // The printer and label toolbar
    private readonly ToolStripSearchDropDown _printer = new(225, Strings.Printer); // room for "Phomemo M110 – direkte via USB"
    private readonly ToolStripSearchDropDown _size = new(120, Strings.FormatTip);
    private readonly NumericUpDown _widthMm = Num(10, 48, 40, 1);
    private readonly NumericUpDown _heightMm = Num(10, 300, 30, 1);
    private readonly NumericUpDown _copies = Num(1, 100, 1, 0);

    /// <summary>The number {counter} has on the first label printed; enabled only when the label uses a counter.</summary>
    private readonly NumericUpDown _counterStart = Num(0, 999999, 1, 0);
    private readonly NumericUpDown _offsetX = Num(-10, 10, 0, 1);

    /// <summary>Print darkness for direct USB; disabled while a Windows driver prints (it has its own).</summary>
    private readonly NumericUpDown _density = Num(DirectPrinter.MinDensity, DirectPrinter.MaxDensity, DirectPrinter.DefaultDensity, 0);
    private readonly List<ToolStripItem> _customSizeItems = [];
    private ToolStripDropDownButton? _printerSettingsButton;   // offset, darkness and calibration

    // The text toolbar
    private readonly ToolStripSearchDropDown _font = new(160, Strings.Font);
    private readonly NumericUpDown _fontSize = Num(4, 200, 14, 0);
    private readonly NumericUpDown _padding = Num(0, 10, 1.5m, 1);
    private readonly Toggle _autoFit, _bold, _border, _rotate, _invert, _showDots;
    private readonly Choice _hAlign, _vAlign;

    private ToolStrip BuildPrinterToolbar()
    {
        var bar = NewToolbar();

        // The main action, filled with the accent colour (see ModernRenderer.AccentTag).
        var print = new ToolStripButton(Strings.Print, Icons.Render(Icons.Print, _iconPx, Theme.OnAccent))
        {
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText, Font = Theme.HeadingFont(9f),
            ToolTipText = Strings.PrintTip, Tag = ModernRenderer.AccentTag,
            Padding = new Padding(Px(8), Px(3), Px(10), Px(3)), Margin = new Padding(Px(4), 1, Px(4), 1),
        };
        print.Click += async (_, _) => await PrintClicked();
        _printButton = print;

        var copies = Host(_copies, 50, Strings.CopiesTip);
        var counterStart = Host(_counterStart, 64, Strings.CounterStartTip);
        var preview = new ToolStripButton(Strings.PreviewTip, _icons.Glyph(Icons.Preview))
        {
            DisplayStyle = ToolStripItemDisplayStyle.Image, ToolTipText = Strings.PreviewTip,
        };
        preview.Click += async (_, _) => await PreviewClicked();
        _printCommands.AddRange([print, preview]);

        _customSizeItems.AddRange([
            new ToolStripLabel(Strings.WidthShort), Host(_widthMm, 56, Strings.WidthTip),
            new ToolStripLabel(Strings.HeightShort), Host(_heightMm, 56, Strings.HeightTip),
            new ToolStripLabel("mm"),
        ]);

        ToolStripButton IconButton(IconGlyph glyph, string tip, Action click)
        {
            var b = new ToolStripButton(tip, _icons.Glyph(glyph)) { DisplayStyle = ToolStripItemDisplayStyle.Image, ToolTipText = tip };
            b.Click += (_, _) => click();
            return b;
        }
        bar.Items.Add(IconButton(Icons.NewDoc, Strings.NewTip, NewLabel));
        bar.Items.Add(IconButton(Icons.Open, Strings.OpenTip, OpenLabel));
        bar.Items.Add(IconButton(Icons.Save, Strings.SaveTip, () => Save()));
        var undoButton = IconButton(Icons.Undo, Strings.UndoTip, UndoClicked);
        var redoButton = IconButton(Icons.Redo, Strings.RedoTip, RedoClicked);
        _undoCommands.Add(undoButton);
        _redoCommands.Add(redoButton);
        bar.Items.Add(undoButton);
        bar.Items.Add(redoButton);
        bar.Items.Add(new ToolStripSeparator());
        bar.Items.Add(print);
        bar.Items.Add(preview);
        bar.Items.Add(new ToolStripSeparator());
        bar.Items.Add(new ToolStripLabel(Strings.Printer));
        bar.Items.Add(_printer);
        var bluetooth = new ToolStripButton(Strings.BtButtonTip, _icons.Glyph(Icons.Bluetooth))
        {
            DisplayStyle = ToolStripItemDisplayStyle.Image, ToolTipText = Strings.BtButtonTip,
        };
        bluetooth.Click += (_, _) => ConnectBluetooth();
        bar.Items.Add(bluetooth);
        bar.Items.Add(BuildPrinterSettingsButton());
        bar.Items.Add(new ToolStripSeparator());
        bar.Items.Add(new ToolStripLabel(Strings.Format));
        bar.Items.Add(_size);
        bar.Items.AddRange(_customSizeItems.ToArray());
        bar.Items.Add(new ToolStripSeparator());
        bar.Items.Add(new ToolStripLabel(Strings.Copies));
        bar.Items.Add(copies);
        bar.Items.Add(new ToolStripLabel(Strings.CounterStart));
        bar.Items.Add(counterStart);
        return CenterItems(bar);
    }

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
        void Row(string label, string hint, NumericUpDown field)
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
        const string date = LabelVariables.Date, time = LabelVariables.Time, counter = LabelVariables.Counter;

        foreach (var (name, token) in new[]
                 {
                     (Strings.VarToday, $"{{{date}}}"),
                     (Strings.VarInDays, $"{{{date}+14}}"),
                     (Strings.VarMonthYear, $"{{{date}:MMMM yyyy}}"),
                     (Strings.VarTime, $"{{{time}}}"),
                     (Strings.VarCounter, $"{{{counter}}}"),
                     (Strings.VarCounter3, $"{{{counter}:000}}"),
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

    private ToolStrip BuildTextToolbar()
    {
        var bar = NewToolbar();
        // Insert first: adding things to the label starts here, before formatting them.
        var insert = new ToolStripDropDownButton(Strings.MenuInsertButton, _icons.Glyph(Icons.Add))
        {
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText, ToolTipText = Strings.InsertTip,
        };
        insert.DropDownItems.AddRange(InsertItems());
        bar.Items.Add(insert);
        bar.Items.Add(new ToolStripSeparator());
        bar.Items.Add(new ToolStripLabel(_icons.Glyph(Icons.FontGlyph)) { ToolTipText = Strings.Font });
        bar.Items.Add(_font);
        bar.Items.Add(Host(_fontSize, 50, Strings.FontSizeTip));
        bar.Items.Add(_autoFit.Button);
        bar.Items.Add(new ToolStripSeparator());
        bar.Items.Add(BuildVariablesButton());
        bar.Items.Add(new ToolStripSeparator());
        bar.Items.Add(_bold.Button);
        bar.Items.Add(new ToolStripSeparator());
        bar.Items.AddRange(_hAlign.Buttons.ToArray());
        bar.Items.Add(new ToolStripSeparator());
        bar.Items.AddRange(_vAlign.Buttons.ToArray());
        bar.Items.Add(new ToolStripSeparator());
        bar.Items.Add(new ToolStripLabel(Strings.Margin));
        bar.Items.Add(Host(_padding, 56, Strings.MarginTip));
        bar.Items.Add(new ToolStripSeparator());
        bar.Items.Add(_border.Button);
        bar.Items.Add(_rotate.Button);
        bar.Items.Add(_invert.Button);
        bar.Items.Add(new ToolStripSeparator());
        bar.Items.Add(_showDots.Button);
        bar.Items.Add(_snapGrid.Button);
        return CenterItems(bar);
    }

    /// <summary>
    /// A toolbar. Flow layout: when the window is too narrow (or the text large) the items wrap to a second row
    /// instead of hiding in an overflow menu, so every field stays in sight.
    /// </summary>
    private ToolStrip NewToolbar() => new()
    {
        LayoutStyle = ToolStripLayoutStyle.Flow,
        ImageScalingSize = IconSize, GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(Px(8), Px(3), Px(8), Px(3)),
        Stretch = true, Font = Font, BackColor = Theme.Surface,
    };

    /// <summary>
    /// Centres every item of a toolbar vertically on its row. Flow layout puts items at the top of the row, so
    /// a label or icon button next to a taller field would sit too high; a margin above and below evens it out.
    /// </summary>
    private ToolStrip CenterItems(ToolStrip bar)
    {
        int row = bar.Items.Cast<ToolStripItem>().Max(i => i.GetPreferredSize(Size.Empty).Height);
        foreach (ToolStripItem item in bar.Items)
        {
            int free = Math.Max(0, row - item.GetPreferredSize(Size.Empty).Height);
            item.Margin = new Padding(item.Margin.Left, free / 2, item.Margin.Right, free - free / 2);
        }
        return bar;
    }

    /// <summary>A field on a toolbar, <paramref name="width"/> wide at 100 % (grown with scaling and text size).</summary>
    private ToolStripControlHost Host(Control control, int width, string tip)
    {
        control.Font = Font;
        control.Width = Tx(width);
        return new ToolStripControlHost(control) { AutoSize = false, Width = Tx(width), Height = control.PreferredSize.Height, ToolTipText = tip, Margin = new Padding(Px(2), 1, Px(2), 1) };
    }

    private static NumericUpDown Num(decimal min, decimal max, decimal value, int decimals) => new()
    {
        Minimum = min, Maximum = max, Value = value, DecimalPlaces = decimals,
        Increment = decimals == 0 ? 1 : 0.5m, TextAlign = HorizontalAlignment.Right,
    };
}
