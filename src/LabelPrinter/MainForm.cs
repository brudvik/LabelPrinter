using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace LabelPrinter;

public sealed partial class MainForm : Form
{
    /// <summary>Debug builds: draws the window to files when asked to (see MainForm.Snapshots.cs).</summary>
    partial void StartSnapshots();

#if DEBUG
    /// <summary>Set while debug snapshots run: closing then leaves the saved settings untouched.</summary>
    private bool _snapshotRun;
#endif

    /// <summary>An entry in the code type list.</summary>
    private sealed record CodeChoice(CodeType Type, string Name)
    {
        public override string ToString() => Name;
    }

    private sealed record SizeChoice(string Name, float WidthMm, float HeightMm)
    {
        public bool IsCustom => WidthMm <= 0;
        public override string ToString() => Name;
    }

    /// <summary>
    /// A toolbar button and a menu item that switch the same thing on and off. The button shows the icon's
    /// outline when off and the filled icon in the accent colour when on, so the state reads at a glance.
    /// </summary>
    private sealed class Toggle
    {
        private bool _syncing;
        private readonly Image _off, _on;
        public ToolStripButton Button { get; }
        public ToolStripMenuItem MenuItem { get; }
        public event Action? Changed;

        public Toggle(string text, Icons icons, IconGlyph glyph, Keys shortcut = Keys.None)
        {
            _off = icons.Glyph(glyph);
            _on = icons.Glyph(glyph, Theme.Accent, filled: true);
            string tip = shortcut == Keys.None ? text : $"{text} ({new KeysConverter().ConvertToString(shortcut)})";
            Button = new ToolStripButton(text, _off) { DisplayStyle = ToolStripItemDisplayStyle.Image, CheckOnClick = true, ToolTipText = tip };
            MenuItem = new ToolStripMenuItem(text, _off) { CheckOnClick = true, ShortcutKeys = shortcut };
            Button.CheckedChanged += (_, _) => Set(Button.Checked);
            MenuItem.CheckedChanged += (_, _) => Set(MenuItem.Checked);
        }

        public bool Checked { get => Button.Checked; set => Set(value); }

        private void Set(bool value)
        {
            if (_syncing) return;
            _syncing = true;
            Button.Checked = value;
            Button.Image = value ? _on : _off;
            MenuItem.Checked = value;
            _syncing = false;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Buttons and menu items where exactly one is chosen (e.g. left / centre / right). The chosen button shows
    /// its filled icon in the accent colour, like a toggle that is on.
    /// </summary>
    private sealed class Choice
    {
        private readonly ToolStripButton[] _buttons;
        private readonly ToolStripMenuItem[] _items;
        private readonly Image[] _off, _on;
        public int Selected { get; private set; }
        public event Action? Changed;

        public Choice(string[] names, Icons icons, IconGlyph[] glyphs)
        {
            _off = glyphs.Select(g => (Image)icons.Glyph(g)).ToArray();
            _on = glyphs.Select(g => (Image)icons.Glyph(g, Theme.Accent, filled: true)).ToArray();
            _buttons = names.Select((n, i) => new ToolStripButton(n, _off[i]) { DisplayStyle = ToolStripItemDisplayStyle.Image, ToolTipText = n }).ToArray();
            _items = names.Select((n, i) => new ToolStripMenuItem(n, _off[i])).ToArray();
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                _buttons[i].Click += (_, _) => Select(index);
                _items[i].Click += (_, _) => Select(index);
            }
        }

        public IEnumerable<ToolStripItem> Buttons => _buttons;
        public ToolStripItem[] MenuItems => _items;

        public void Select(int index, bool notify = true)
        {
            Selected = Math.Clamp(index, 0, _buttons.Length - 1);
            for (int i = 0; i < _buttons.Length; i++)
            {
                _buttons[i].Checked = _items[i].Checked = i == Selected;
                _buttons[i].Image = i == Selected ? _on[i] : _off[i];
            }
            if (notify) Changed?.Invoke();
        }
    }

    // ---------- controls ----------

    private readonly Icons _icons;
    private readonly int _iconPx;
    private readonly AppSettings _settings = AppSettings.Load();

    private readonly TextBox _text = new()
    {
        Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.None, Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None, Font = Theme.UiFont(12f), // grows with Windows' text size like the rest
    };
    // The code section under the text: kind of code, what it holds, and what is wrong with it if anything.
    private readonly SearchDropDown _codeType = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 4) };
    private readonly TextBox _codeData = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 0, 0, 2) };
    private readonly Label _codeProblem = new() { AutoSize = true, Visible = false, Margin = new Padding(0, 4, 0, 0) };
    private string? _codeProblemText;             // why the code is not on the label, if it is not
    private TextBox _insertTarget;                // where the Variables menu inserts: the text, or the code field

    // The picture section: a logo or photo, kept as the PNG stored in the .label file and as an image to draw.
    private string? _pictureData;                 // base64 PNG, as saved; null for none
    private Image? _picture;                      // _pictureData decoded
    private readonly CheckBox _pictureDither = new() { AutoSize = true, Checked = true, Margin = new Padding(0, 4, 0, 0) };
    private readonly Label _pictureInfo = new() { AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
    private readonly ModernButton _pictureRemove = new();

    // The list section: a CSV file to print one label per row from.
    private LabelData? _data;                     // the list, if one is open and could be read
    private string? _dataFile;                    // its file (kept even if it could not be read, to show why)
    private int _dataRow;                         // the row the preview shows
    private readonly Label _dataInfo = new() { AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
    private readonly Label _dataRowLabel = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(6, 0, 6, 0) };
    private readonly ModernButton _dataRemove = new();
    private readonly FlowLayoutPanel _dataNavigator = new() { AutoSize = true, WrapContents = false, Margin = new Padding(0, 6, 0, 0) };
    private readonly List<ToolStripItem> _columnMenuItems = [];   // the list's columns in the Variables menu

    // The text column's cards. Code, picture and list fold away when not in use (see UpdateCards).
    private Card? _codeCard, _pictureCard, _dataCard;

    private readonly PictureBox _preview = new();   // the canvas the label is drawn on (see MainForm.Preview.cs)
    private readonly SplitContainer _split = new() { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, SplitterWidth = 5 };

    // Toolbar: printer and label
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

    // Toolbar: text
    private readonly ToolStripSearchDropDown _font = new(160, Strings.Font);
    private readonly NumericUpDown _fontSize = Num(4, 200, 14, 0);
    private readonly NumericUpDown _padding = Num(0, 10, 1.5m, 1);
    private readonly Toggle _autoFit, _bold, _border, _rotate, _invert, _showDots;
    private readonly Choice _hAlign, _vAlign;

    // Status bar
    private readonly StatusPill _stateLabel = new() { Text = Strings.PillChecking, ToolTipText = Strings.CheckingPrinter };
    private readonly ToolStripStatusLabel _connectionLabel = new() { ToolTipText = Strings.ConnTip };
    private readonly ToolStripStatusLabel _batteryLabel = new() { ToolTipText = Strings.BatteryTip, Visible = false, Margin = new Padding(8, 3, 0, 2) };
    private readonly ToolStripStatusLabel _firmwareLabel = new() { ForeColor = Theme.TextSecondary };
    private readonly ToolStripStatusLabel _messageLabel = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };

    // While a print job runs: the commands that start one are disabled and a moving bar shows it is busy.
    // Over Bluetooth a job takes a few seconds, and a second press would print everything twice.
    private bool _printing;

    // Undo and redo: snapshots of the whole label. Every change ends in UpdateTitle, which records it.
    private UndoHistory<LabelDocument>? _history;      // created once the window has loaded its label
    private bool _rebasing;                            // a change the user did not make (counter after printing)
    private readonly List<ToolStripItem> _undoCommands = [];
    private readonly List<ToolStripItem> _redoCommands = [];
    private string? _busyMessage;   // the progress text shown, cleared at the end unless a result replaced it
    private readonly List<ToolStripItem> _printCommands = [];
    private ToolStripButton _printButton = null!;
    private readonly ToolStripProgressBar _printProgress = new() { Style = ProgressBarStyle.Marquee, Visible = false, MarqueeAnimationSpeed = 30 };
    private readonly ToolStripStatusLabel _sizeLabel = new() { ForeColor = Theme.TextSecondary };

    // ---------- state ----------

    /// <summary>Set when the user picked another language or appearance: Program opens the window again.</summary>
    public bool ReopenWindow { get; private set; }

    private Bitmap? _label;
    private bool _loading = true;
    private string? _firmware;
    private readonly System.Windows.Forms.Timer _statusTimer = new() { Interval = 4000 };
    private readonly SemaphoreSlim _usb = new(1, 1);   // one conversation with the printer at a time
    private DateTime _quietUntil = DateTime.MinValue;   // no status queries while a job is being sent
    private int _bluetoothTicks;                        // counts status timer ticks, to poll Bluetooth less often

    private string? _currentFile;                // the .label file on screen, if any
    private LabelDocument? _savedDocument;       // that file's content as last opened or saved
    private bool _discardOnClose;                // "don't save" was chosen when closing
    private readonly string? _openAtStart;       // a file given on the command line
    private readonly ToolStripMenuItem _recentMenu = new();

    public MainForm(string? openAtStart = null)
    {
        _openAtStart = openAtStart;
        _insertTarget = _text;
        Text = Strings.AppTitle;
        StartPosition = FormStartPosition.CenterScreen;
        // At the screen's scaling (the saved size from last time replaces this, in ApplySettings).
        float dpi = DeviceDpi / 96f;
        ClientSize = new Size((int)(1180 * dpi), (int)(720 * dpi));
        MinimumSize = new Size((int)(800 * dpi), (int)(500 * dpi));
        // Windows 11's typeface, grown with Windows' "Text size" setting (Accessibility) so larger text
        // reaches the whole window; sizes below that depend on text are measured from the font, not fixed.
        Font = Theme.UiFont();
        BackColor = Theme.Surface;
        if (Environment.ProcessPath is string exe) Icon = Icon.ExtractAssociatedIcon(exe);

        _iconPx = (int)Math.Round(16 * DeviceDpi / 96f);
        _icons = new Icons(_iconPx);
        ToolStripManager.Renderer = new ModernRenderer();

        _autoFit = new Toggle(Strings.AutoFit, _icons, Icons.FitToBox);
        _bold = new Toggle(Strings.Bold, _icons, Icons.Bold, Keys.Control | Keys.B);
        _border = new Toggle(Strings.Border, _icons, Icons.Square);
        _rotate = new Toggle(Strings.Rotate, _icons, Icons.Rotate);
        _invert = new Toggle(Strings.Invert, _icons, Icons.Invert);
        _showDots = new Toggle(Strings.ShowDots, _icons, Icons.Grid);
        _hAlign = new Choice([Strings.AlignLeft, Strings.AlignCenter, Strings.AlignRight], _icons,
            [Icons.AlignLeft, Icons.AlignCenter, Icons.AlignRight]);
        _vAlign = new Choice([Strings.AlignTop, Strings.AlignMiddle, Strings.AlignBottom], _icons,
            [Icons.AlignTop, Icons.AlignMiddle, Icons.AlignBottom]);

        foreach (var field in new[] { _printer, _size, _font })
            field.Fit(Font, DeviceDpi / 96f, Theme.TextScale);

        var statusStrip = BuildStatusBar();
        var textBar = BuildTextToolbar();
        var printBar = BuildPrinterToolbar();
        var menu = BuildMenu();
        BuildBody();

        // Docking: the fill area first, then the bars from the inside out.
        Controls.Add(_split);
        Controls.Add(textBar);
        Controls.Add(printBar);
        Controls.Add(menu);
        Controls.Add(statusStrip);
        MainMenuStrip = menu;

        LoadPrinters();
        LoadFonts();
        LoadSizes();
        ApplySettings();
        UpdateConnectionLabel(); // the printer from last time is chosen now
        ResetUndo(); // the label from last time is where undo starts
        WireEvents();

        _loading = false;
        ApplySizeChoice();
        UpdateTitle();
        StartSnapshots();
    }

    // ---------- building the window ----------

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
        edit.DropDownItems.AddRange([undo, redo, redoAlt]);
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

        var view = new ToolStripMenuItem(Strings.MenuView);
        view.DropDownItems.AddRange(ZoomMenuItems());
        view.DropDownItems.Add(new ToolStripSeparator());
        view.DropDownItems.Add(_showDots.MenuItem);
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

        menu.Items.AddRange([file, edit, format, view, help]);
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
        return CenterItems(bar);
    }

    private StatusStrip BuildStatusBar()
    {
        var strip = new StatusStrip { ImageScalingSize = IconSize, SizingGrip = false, Font = Font, BackColor = Theme.Surface };
        strip.ShowItemToolTips = true; // the pill's tooltip has the printer's full state
        // A status bar uses its own system renderer unless told otherwise (in dark mode as well): use the app's.
        strip.RenderMode = ToolStripRenderMode.ManagerRenderMode;
        // The fields' own background is the system control colour, a lighter box in dark mode: use the bar's.
        foreach (var field in new ToolStripItem[] { _connectionLabel, _batteryLabel, _firmwareLabel, _messageLabel, _sizeLabel, _printProgress })
            field.BackColor = Theme.Surface;
        strip.Padding = new Padding(Px(6), Px(2), Px(10), Px(2));
        // State pill, connection and battery together at the left; separators rather than label borders
        // (those are drawn glaring white in dark mode).
        strip.Items.AddRange([_stateLabel, _connectionLabel, _batteryLabel, new ToolStripSeparator(), _firmwareLabel,
            new ToolStripSeparator(), _messageLabel, _printProgress, new ToolStripSeparator(), _sizeLabel]);
        UpdateConnectionLabel();
        return strip;
    }

    /// <summary>
    /// The code section at the bottom of the text column:
    /// a "Code" header, the kind of code, a field for what it holds, and a message when it cannot be drawn.
    /// </summary>
    private Control BuildCodeSection()
    {
        _codeCard = new Card(Strings.CodeHeader, Icons.QrCode, _icons, collapsible: true);
        var section = _codeCard.Body;
        _codeType.Items.AddRange([
            new CodeChoice(CodeType.None, Strings.CodeNone),
            new CodeChoice(CodeType.QrCode, Strings.CodeQr),
            new CodeChoice(CodeType.Code128, Strings.CodeCode128),
            new CodeChoice(CodeType.Ean13, Strings.CodeEan13),
        ]);
        _codeType.SelectedIndex = 0;
        _codeType.Font = Font;
        _codeType.Height = _codeType.FittingHeight;
        _codeType.Margin = new Padding(0, Px(2), 0, Px(8));
        new ToolTip().SetToolTip(_codeType, Strings.CodeTypeTip);
        section.Controls.Add(_codeType);
        section.Controls.Add(new FieldFrame(_codeData) { Dock = DockStyle.Fill });
        // Orange-red that reads on both light and dark backgrounds.
        _codeProblem.ForeColor = Theme.IsDark ? Color.FromArgb(255, 160, 100) : Color.FromArgb(190, 60, 0);
        _codeProblem.Margin = new Padding(0, Px(6), 0, 0);
        section.Controls.Add(_codeProblem);
        section.Resize += (_, _) => _codeProblem.MaximumSize = new Size(Math.Max(50, section.ClientSize.Width), 0);
        return _codeCard;
    }

    /// <summary>
    /// The picture section under the code: choose or remove a logo or photo, and how it becomes black and white.
    /// </summary>
    private Control BuildPictureSection()
    {
        _pictureCard = new Card(Strings.PictureHeader, Icons.Image, _icons, collapsible: true);
        var section = _pictureCard.Body;
        var open = new ModernButton { Text = Strings.PictureOpen, Image = _icons.Glyph(Icons.ImageAdd), Margin = new Padding(0, Px(2), Px(8), 0) };
        open.Click += (_, _) => ChoosePicture();
        _pictureRemove.Text = Strings.PictureRemove;
        _pictureRemove.Image = _icons.Glyph(Icons.Delete);
        _pictureRemove.Margin = new Padding(0, Px(2), 0, 0);
        _pictureRemove.Click += (_, _) => SetPicture(null);
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        buttons.Controls.AddRange([open, _pictureRemove]);
        section.Controls.Add(buttons);
        _pictureDither.Text = Strings.PictureDither;
        _pictureDither.Margin = new Padding(0, Px(10), 0, 0);
        new ToolTip().SetToolTip(_pictureDither, Strings.PictureDitherTip);
        section.Controls.Add(_pictureDither);
        _pictureInfo.ForeColor = Theme.TextSecondary;
        _pictureInfo.Margin = new Padding(0, Px(6), 0, 0);
        section.Controls.Add(_pictureInfo);
        section.Resize += (_, _) => _pictureInfo.MaximumSize = new Size(Math.Max(50, section.ClientSize.Width), 0);
        UpdatePictureSection();
        return _pictureCard;
    }

    /// <summary>Lets the user pick a picture file; it is shrunk and kept in the label.</summary>
    private void ChoosePicture()
    {
        using var dlg = new OpenFileDialog
        {
            Filter = Strings.PictureFilter,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            SetPicture(Convert.ToBase64String(ImageDithering.ForLabel(dlg.FileName)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageDialog.Error(this, ex.Message, Strings.PictureOpenFailed);
        }
        catch (Exception ex) when (ex is ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
        {
            // GDI+ reports a file it cannot decode as one of these, without a useful message.
            MessageDialog.Error(this, Strings.PictureNotAPicture, Strings.PictureOpenFailed);
        }
    }

    /// <summary>
    /// Uses this picture (base64 PNG; null removes it). A stored picture that cannot be decoded is dropped,
    /// so a damaged file still opens.
    /// </summary>
    private void SetPicture(string? data)
    {
        // The old picture is left to the garbage collector, not disposed: a print running in the
        // background may still be drawing it.
        _picture = null;
        _pictureData = null;
        if (data is not null)
        {
            try
            {
                // Image.FromStream needs its stream for the image's lifetime; a Bitmap copy does not.
                using var stream = new MemoryStream(Convert.FromBase64String(data));
                using var decoded = Image.FromStream(stream);
                _picture = new Bitmap(decoded);
                _pictureData = data;
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException) { }
        }
        UpdatePictureSection();
        if (!_loading)
        {
            UpdatePreview();
            UpdateTitle();
        }
    }

    /// <summary>Shows whether there is a picture, and its size.</summary>
    private void UpdatePictureSection()
    {
        _pictureRemove.Enabled = _picture is not null;
        _pictureDither.Enabled = _picture is not null;
        _pictureInfo.Text = _picture is null ? Strings.PictureNone : string.Format(Strings.PictureInfo, _picture.Width, _picture.Height);
        UpdateCards();
    }

    /// <summary>
    /// The list section at the bottom of the text column: open or remove a CSV list, what it holds,
    /// and arrows to page through its rows in the preview.
    /// </summary>
    private Control BuildDataSection()
    {
        _dataCard = new Card(Strings.DataHeader, Icons.Table, _icons, collapsible: true);
        var section = _dataCard.Body;
        var open = new ModernButton { Text = Strings.DataOpen, Image = _icons.Glyph(Icons.DocumentTable), Margin = new Padding(0, Px(2), Px(8), 0) };
        open.Click += (_, _) => OpenDataFile();
        _dataRemove.Text = Strings.DataClose;
        _dataRemove.Image = _icons.Glyph(Icons.Clear);
        _dataRemove.Margin = new Padding(0, Px(2), 0, 0);
        _dataRemove.Click += (_, _) => SetDataFile(null);
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        buttons.Controls.AddRange([open, _dataRemove]);
        section.Controls.Add(buttons);

        _dataInfo.ForeColor = Theme.TextSecondary;
        _dataInfo.Margin = new Padding(0, Px(8), 0, 0);
        section.Controls.Add(_dataInfo);
        ModernButton Arrow(IconGlyph glyph, string tip, int step)
        {
            var b = new ModernButton { Image = _icons.Glyph(glyph), Margin = Padding.Empty, AccessibleName = tip };
            new ToolTip().SetToolTip(b, tip);
            b.Click += (_, _) => ShowDataRow(_dataRow + step);
            return b;
        }
        _dataNavigator.Controls.AddRange([Arrow(Icons.ChevronLeft, Strings.DataPrevTip, -1), _dataRowLabel,
            Arrow(Icons.ChevronRight, Strings.DataNextTip, +1)]);
        _dataNavigator.Margin = new Padding(0, Px(8), 0, 0);
        section.Controls.Add(_dataNavigator);
        section.Resize += (_, _) => _dataInfo.MaximumSize = new Size(Math.Max(50, section.ClientSize.Width), 0);
        UpdateDataSection();
        return _dataCard;
    }

    /// <summary>The row of the list the preview shows, or null without a list.</summary>
    private IReadOnlyDictionary<string, string>? PreviewRow =>
        _data is { Rows.Count: > 0 } d ? d.Rows[Math.Clamp(_dataRow, 0, d.Rows.Count - 1)] : null;

    /// <summary>Lets the user pick a CSV file to print from.</summary>
    private void OpenDataFile()
    {
        string? folder = _dataFile is not null ? Path.GetDirectoryName(_dataFile) : null;
        using var dlg = new OpenFileDialog
        {
            Filter = Strings.DataFilter,
            InitialDirectory = folder is not null && Directory.Exists(folder) ? folder : SuggestedFolder(),
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            SetDataFile(dlg.FileName, showErrors: true);
    }

    /// <summary>
    /// Uses this CSV file as the list (null removes it) and reads it. If it cannot be read the path is kept,
    /// so the section can say why and the label file still remembers it.
    /// </summary>
    private void SetDataFile(string? path, bool showErrors = false)
    {
        _dataFile = path;
        _data = null;
        _dataRow = 0;
        if (path is not null)
            ReloadData(showErrors);
        UpdateDataSection();
        if (!_loading)
        {
            UpdatePreview();
            UpdateTitle();
        }
    }

    /// <summary>Reads the list file again (it may have been edited since). Returns false if it could not be read.</summary>
    private bool ReloadData(bool showErrors)
    {
        if (_dataFile is null) return true;
        try
        {
            _data = LabelData.Load(_dataFile);
            _dataRow = Math.Clamp(_dataRow, 0, Math.Max(0, _data.Rows.Count - 1));
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _data = null;
            if (showErrors) MessageDialog.Error(this, ex.Message, Strings.DataOpenFailed);
            return false;
        }
    }

    /// <summary>Shows what the list holds (or why it could not be read) and the row being previewed.</summary>
    private void UpdateDataSection()
    {
        _dataRemove.Enabled = _dataFile is not null;
        _dataNavigator.Visible = _data is { Rows.Count: > 1 };
        _dataInfo.ForeColor = _dataFile is not null && _data is null ? _codeProblem.ForeColor : Theme.TextSecondary;
        _dataInfo.Text = (_dataFile, _data) switch
        {
            (null, _) => Strings.DataNone,
            (_, null) => string.Format(Strings.DataNotFound, _dataFile),
            (_, LabelData d) => string.Format(Strings.DataInfo, Path.GetFileName(_dataFile), d.Rows.Count,
                string.Join(", ", d.Columns)),
        };
        if (_data is { Rows.Count: > 0 } data)
            _dataRowLabel.Text = string.Format(Strings.DataRow, _dataRow + 1, data.Rows.Count);
        UpdateCards();
        UpdatePreviewBar();
    }

    /// <summary>
    /// Says in each card's header what it holds (shown while the card is closed). With <paramref name="reset"/>
    /// (a label was opened or started) the cards in use open and the others close, so the text gets the room.
    /// </summary>
    private void UpdateCards(bool reset = false)
    {
        if (_codeCard is null || _pictureCard is null || _dataCard is null) return; // still being built
        bool code = SelectedCodeType != CodeType.None, picture = _picture is not null, list = _dataFile is not null;
        string? codeName = (_codeType.SelectedItem as CodeChoice)?.Name;
        _codeCard.Summary = !code ? Strings.CardNone
            : string.IsNullOrWhiteSpace(_codeData.Text) ? codeName
            : $"{codeName} · {_codeData.Text}";
        _pictureCard.Summary = _picture is null ? Strings.CardNone : string.Format(Strings.PictureInfo, _picture.Width, _picture.Height);
        _dataCard.Summary = (_dataFile, _data) switch
        {
            (null, _) => Strings.CardNone,
            (_, null) => Path.GetFileName(_dataFile),
            (_, LabelData d) => string.Format(Strings.DataSummary, Path.GetFileName(_dataFile), d.Rows.Count),
        };
        if (reset)
        {
            _codeCard.Expanded = code;
            _pictureCard.Expanded = picture;
            _dataCard.Expanded = list;
        }
    }

    /// <summary>Shows another row of the list in the preview (wrapping around at the ends).</summary>
    private void ShowDataRow(int row)
    {
        if (_data is not { Rows.Count: > 0 } d) return;
        _dataRow = (row % d.Rows.Count + d.Rows.Count) % d.Rows.Count;
        UpdateDataSection();
        UpdatePreview();
    }

    private CodeType SelectedCodeType => (_codeType.SelectedItem as CodeChoice)?.Type ?? CodeType.None;

    /// <summary>The data field is only usable with a code type, and hints at what that type takes.</summary>
    private void UpdateCodeField()
    {
        _codeData.Enabled = SelectedCodeType != CodeType.None;
        _codeData.PlaceholderText = SelectedCodeType switch
        {
            CodeType.QrCode => Strings.CodeDataQr,
            CodeType.Code128 => Strings.CodeDataCode128,
            CodeType.Ean13 => Strings.CodeDataEan13,
            _ => "",
        };
    }

    /// <summary>
    /// The text column: the text card fills it, the code, picture and list cards stack below, with even gaps
    /// on the window's surface colour.
    /// </summary>
    private void BuildBody()
    {
        var textCard = new Card(Strings.TextHeader, Icons.TextSection, _icons, collapsible: false, fill: true)
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty,
        };
        _text.BackColor = Theme.Card; // dark mode gives text boxes their own shade; keep the card one colour
        _text.ForeColor = Theme.Text;
        _text.PlaceholderText = Strings.TextPlaceholder;
        _text.Margin = new Padding(0, Px(2), 0, 0);
        textCard.Body.Controls.Add(_text);

        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
            BackColor = Theme.Surface, Margin = Padding.Empty, Padding = Padding.Empty,
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var card in new[] { BuildCodeSection(), BuildPictureSection(), BuildDataSection() })
        {
            card.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            card.Margin = new Padding(0, Px(8), 0, 0);
            stack.Controls.Add(card);
        }

        _split.BackColor = Theme.Surface; // the splitter between the column and the preview
        _split.Panel1.BackColor = Theme.Surface;
        _split.Panel1MinSize = Px(220);

        // The cards sit in an inner column. It is as tall as the panel, but never shorter than the open cards
        // plus room for three lines of text: when the panel is shorter than that (a small window, large text)
        // the panel scrolls rather than squeezing the text away. The column is sized here, not docked:
        // a docked child makes a scrolling panel's area grow with it.
        var column = new Panel { BackColor = Theme.Surface, Padding = new Padding(Px(12), Px(12), Px(4), Px(12)) };
        // Docking order: the filling text card first, then the stack at the bottom.
        column.Controls.Add(textCard);
        column.Controls.Add(stack);
        _split.Panel1.AutoScroll = true;
        _split.Panel1.Controls.Add(column);
        bool sizing = false;
        void SizeColumn()
        {
            if (sizing) return;
            sizing = true;
            int textMin = Px(48) + 3 * _text.Font.Height + Px(24);
            int needed = column.Padding.Vertical + textMin + stack.Height;
            var panel = _split.Panel1;
            int height = Math.Max(panel.ClientSize.Height, needed);
            // The panel's width less a scroll bar when the column will be taller than the panel.
            int width = panel.Width - (height > panel.Height ? SystemInformation.VerticalScrollBarWidth : 0);
            column.Bounds = new Rectangle(panel.AutoScrollPosition.X, panel.AutoScrollPosition.Y, Math.Max(0, width), height);
            sizing = false;
        }
        _split.Panel1.Resize += (_, _) => SizeColumn();
        stack.SizeChanged += (_, _) => SizeColumn();
        SizeColumn();
        BuildPreview();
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

    private Size IconSize => new(_iconPx, _iconPx);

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

    /// <summary>A length at 100 % display scaling in pixels at the window's scaling.</summary>
    private int Px(int logical) => (int)Math.Round(logical * DeviceDpi / 96f);

    /// <summary>A width that holds text (a number field, a list), grown with Windows' text size setting too.</summary>
    private int Tx(int logical) => (int)Math.Round(logical * DeviceDpi / 96f * Theme.TextScale);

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

    // ---------- data and settings ----------

    /// <summary>How the direct USB choice is stored in the settings (Windows printers by name).</summary>
    private const string DirectUsbKey = "usb";

    /// <summary>How a Bluetooth printer is stored in the settings: this, then its address.</summary>
    private const string BluetoothKeyPrefix = "bt:";

    /// <summary>A Bluetooth printer in the printer list.</summary>
    private sealed record BluetoothChoice(ulong Address, string Name)
    {
        public override string ToString() => string.Format(Strings.BtPrinterItem, Name);
        public string Key => BluetoothKeyPrefix + BluetoothPrinters.FormatAddress(Address);
    }

    /// <summary>
    /// First in the list: the M110S straight over USB, no driver needed. Then Bluetooth printers connected
    /// before, then Windows' printers.
    /// </summary>
    private void LoadPrinters()
    {
        _printer.Items.Add(Strings.DirectUsbPrinter);
        foreach (var saved in _settings.BluetoothPrinters)
            if (BluetoothPrinters.TryParseAddress(saved.Address, out ulong address))
                _printer.Items.Add(new BluetoothChoice(address, saved.Name));
        foreach (var p in LabelPrintService.InstalledPrinters())
            _printer.Items.Add(p);
    }

    /// <summary>Printing without a Windows driver: over USB or Bluetooth, with the app's own printer commands.</summary>
    private bool PrintsDirect => _printer.SelectedIndex == 0 || _printer.SelectedItem is BluetoothChoice;

    /// <summary>
    /// Where status queries and direct prints go: the chosen Bluetooth printer, otherwise USB
    /// (also when a Windows driver prints: it is the same printer on the cable).
    /// </summary>
    private PrinterPort CurrentPort => _printer.SelectedItem is BluetoothChoice b ? new PrinterPort(b.Address) : PrinterPort.Usb;

    /// <summary>Finds, pairs and tests a Bluetooth printer, then adds it to the list and selects it.</summary>
    private void ConnectBluetooth()
    {
        using var dlg = new BluetoothDialog();
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.Chosen is not { } chosen) return;

        var choice = new BluetoothChoice(chosen.Address, chosen.Name);
        int index = _printer.Items.FindIndex(i => i is BluetoothChoice b && b.Address == chosen.Address);
        if (index < 0)
        {
            // After USB and the other Bluetooth printers, before Windows' printers.
            index = 1 + _printer.Items.Count(i => i is BluetoothChoice);
            _printer.Items.Insert(index, choice);
            _settings.BluetoothPrinters.Add(new SavedBluetoothPrinter(BluetoothPrinters.FormatAddress(chosen.Address), chosen.Name));
        }
        _printer.SelectedIndex = index;
        _settings.Printer = choice.Key;
        _settings.Save();
        _messageLabel.Text = string.Format(Strings.BtConnected, chosen.Name);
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
        var session = s.Session ?? new LabelDocument { Text = Strings.SampleText };
        if (Localization.IsSampleText(session.Text))
            session = session with { Text = Strings.SampleText };
        ApplyDocument(session, s.CurrentFile);

        if (s.CurrentFile is string file && File.Exists(file))
        {
            _currentFile = file;
            try { _savedDocument = LabelDocument.Load(file); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { _savedDocument = null; }
        }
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
        s.LabelOffsetMm = _offsetX.Value;
        s.Density = (int)_density.Value;
        s.Session = _discardOnClose && _savedDocument is not null ? _savedDocument : CurrentDocument();
        s.CurrentFile = _currentFile;
        s.SplitterDistance = _split.SplitterDistance;
        s.WindowMaximized = WindowState == FormWindowState.Maximized;
        var wb = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        s.WindowBounds = [wb.X, wb.Y, wb.Width, wb.Height];
        s.Save();
    }

    private static decimal Clamp(decimal value, NumericUpDown n) => Math.Clamp(value, n.Minimum, n.Maximum);

    /// <summary>How a size choice is stored: preset name, or "custom" whatever the language.</summary>
    private static string SizeKey(SizeChoice c) => c.IsCustom ? LabelDocument.CustomSize : c.Name;

    /// <summary>The label as the window shows it now.</summary>
    private LabelDocument CurrentDocument() => new()
    {
        LabelSize = _size.SelectedItem is SizeChoice c ? SizeKey(c) : new LabelDocument().LabelSize,
        WidthMm = _widthMm.Value,
        HeightMm = _heightMm.Value,
        Text = LabelDocument.NormalizeText(_text.Text),
        FontFamily = _font.SelectedItem as string ?? "Arial",
        FontSizePt = _fontSize.Value,
        AutoFit = _autoFit.Checked,
        Bold = _bold.Checked,
        HAlign = _hAlign.Selected,
        VAlign = _vAlign.Selected,
        PaddingMm = _padding.Value,
        Border = _border.Checked,
        Rotate90 = _rotate.Checked,
        Invert = _invert.Checked,
        CodeType = SelectedCodeType,
        CodeData = _codeData.Text.Trim(),
        CounterNext = (int)_counterStart.Value,
        DataFile = _dataFile,
        Picture = _pictureData,
        PictureDither = _pictureDither.Checked,
    };

    /// <summary>Shows a label in the window. Returns a warning if something could not be used as saved.</summary>
    /// <param name="labelPath">The .label file the document came from, to find a list moved along with it.</param>
    private string? ApplyDocument(LabelDocument d, string? labelPath = null)
    {
        string? warning = null;
        bool wasLoading = _loading;
        _loading = true;
        try
        {
            var size = _size.Items.Cast<SizeChoice>().FirstOrDefault(c => SizeKey(c) == d.LabelSize);
            _size.SelectedItem = size ?? _size.Items[0];
            _widthMm.Value = Clamp(d.WidthMm, _widthMm);
            _heightMm.Value = Clamp(d.HeightMm, _heightMm);

            int f = _font.Items.IndexOf(d.FontFamily);
            if (f < 0)
            {
                f = Math.Max(0, _font.Items.IndexOf("Arial"));
                warning = string.Format(Strings.FontMissing, d.FontFamily, _font.Items[f]);
            }
            _font.SelectedIndex = f;
            _fontSize.Value = Clamp(d.FontSizePt, _fontSize);
            _padding.Value = Clamp(d.PaddingMm, _padding);
            _autoFit.Checked = d.AutoFit;
            _bold.Checked = d.Bold;
            _border.Checked = d.Border;
            _rotate.Checked = d.Rotate90;
            _invert.Checked = d.Invert;
            // An unknown type (a file from a newer version) shows as no code rather than failing.
            _codeType.SelectedItem = _codeType.Items.Cast<CodeChoice>().FirstOrDefault(c => c.Type == d.CodeType) ?? _codeType.Items[0];
            _codeData.Text = d.CodeData;
            UpdateCodeField();
            _counterStart.Value = Clamp(d.CounterNext, _counterStart);
            SetDataFile(LabelDocument.ResolveDataFile(d.DataFile, labelPath));
            SetPicture(d.Picture);
            _pictureDither.Checked = d.PictureDither;
            _hAlign.Select(d.HAlign, notify: false);
            _vAlign.Select(d.VAlign, notify: false);
            _text.Text = LabelDocument.ForTextBox(d.Text);
            _text.SelectionStart = _text.TextLength;
            _fontSize.Enabled = !_autoFit.Checked;
        }
        finally
        {
            _loading = wasLoading;
        }
        if (!_loading) ApplySizeChoice(); // also redraws the preview
        return warning;
    }

    // ---------- files ----------

    private bool IsModified => _currentFile is not null && _savedDocument != CurrentDocument();

    private string DocumentName => _currentFile is null ? Strings.Untitled : Path.GetFileNameWithoutExtension(_currentFile);

    private void UpdateTitle()
    {
        Text = $"{DocumentName}{(IsModified ? " *" : "")} – {Strings.AppTitle}";
        NoteChange();
    }

    // ---------- undo and redo ----------

    /// <summary>
    /// Records the label as it is now as an undo step, if it changed. Called from <see cref="UpdateTitle"/>,
    /// which every change to the label ends in.
    /// </summary>
    private void NoteChange()
    {
        if (_history is null || _loading) return;
        var now = CurrentDocument();
        if (_rebasing) _history.Rebase(now);
        else _history.Record(now, DateTime.UtcNow);
        UpdateUndoCommands();
    }

    /// <summary>Starts the undo history over from the label as shown (a new label, an opened file).</summary>
    private void ResetUndo()
    {
        var now = CurrentDocument();
        if (_history is null)
            // Only the text and code typed count as typing, which is merged into one step per word or so.
            _history = new UndoHistory<LabelDocument>(now, (a, b) => a with { Text = b.Text, CodeData = b.CodeData } == b);
        else
            _history.Reset(now);
        UpdateUndoCommands();
        UpdateCards(reset: true); // a new or opened label: open the cards it uses, close the rest
    }

    private void UndoClicked() => ShowHistoryState(_history?.Undo());
    private void RedoClicked() => ShowHistoryState(_history?.Redo());

    /// <summary>Puts a state from the history back in the window.</summary>
    private void ShowHistoryState(LabelDocument? state)
    {
        if (state is null) return;
        int caret = _text.SelectionStart;
        ApplyDocument(state, _currentFile);
        _text.SelectionStart = Math.Min(caret, _text.TextLength); // keep the cursor roughly where it was
        UpdatePreview();
        UpdateTitle(); // the history already holds this state, so this records nothing
    }

    private void UpdateUndoCommands()
    {
        foreach (var c in _undoCommands) c.Enabled = _history?.CanUndo == true;
        foreach (var c in _redoCommands) c.Enabled = _history?.CanRedo == true;
    }

    /// <summary>
    /// Before replacing the label: offers to save unsaved work. Returns false if the user cancelled.
    /// A label that is not a file yet counts as unsaved once it has text of its own.
    /// </summary>
    private bool ConfirmDiscard()
    {
        bool unsaved = _currentFile is null
            ? !string.IsNullOrWhiteSpace(_text.Text) && !Localization.IsSampleText(_text.Text)
            : IsModified;
        if (!unsaved) return true;

        var answer = MessageDialog.AskSave(this, DocumentName);
        return answer switch
        {
            DialogResult.Yes => Save(),
            DialogResult.No => true,
            _ => false,
        };
    }

    /// <summary>A new, empty label with the same size and formatting.</summary>
    private void NewLabel()
    {
        if (!ConfirmDiscard()) return;
        _currentFile = null;
        _savedDocument = null;
        _text.Clear();
        ResetUndo();
        UpdateTitle();
        _text.Focus();
    }

    private void OpenLabel()
    {
        if (!ConfirmDiscard()) return;
        using var dlg = new OpenFileDialog { Filter = Strings.FileFilter, InitialDirectory = SuggestedFolder() };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            OpenFile(dlg.FileName);
    }

    /// <summary>Opens a label file. Call ConfirmDiscard first.</summary>
    private void OpenFile(string path)
    {
        if (!File.Exists(path))
        {
            _settings.RecentFiles.RemoveAll(f => string.Equals(f, path, StringComparison.OrdinalIgnoreCase));
            RebuildRecentMenu();
            MessageDialog.Warning(this, string.Format(Strings.FileNotFound, path), Strings.OpenFailed);
            return;
        }

        LabelDocument doc;
        try
        {
            doc = LabelDocument.Load(path);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageDialog.Error(this, ex.Message, Strings.OpenFailed);
            return;
        }

        string? warning = ApplyDocument(doc, path);
        _currentFile = path;
        ResetUndo();
        _savedDocument = CurrentDocument(); // as shown, e.g. after a missing font was replaced
        _settings.AddRecentFile(path);
        RebuildRecentMenu();
        UpdateTitle();
        _messageLabel.Text = warning ?? string.Format(Strings.Opened, Path.GetFileName(path));
    }

    private bool Save() => _currentFile is null ? SaveAs() : SaveTo(_currentFile);

    private bool SaveAs()
    {
        using var dlg = new SaveFileDialog
        {
            Filter = Strings.FileFilter,
            DefaultExt = LabelDocument.FileExtension.TrimStart('.'),
            AddExtension = true,
            InitialDirectory = SuggestedFolder(),
            FileName = _currentFile is null ? SuggestedFileName() : Path.GetFileName(_currentFile),
        };
        return dlg.ShowDialog(this) == DialogResult.OK && SaveTo(dlg.FileName);
    }

    private bool SaveTo(string path)
    {
        try
        {
            var doc = CurrentDocument();
            doc.Save(path);
            _currentFile = path;
            _savedDocument = doc;
            _settings.AddRecentFile(path);
            RebuildRecentMenu();
            UpdateTitle();
            _messageLabel.Text = string.Format(Strings.Saved, Path.GetFileName(path));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageDialog.Error(this, ex.Message, Strings.SaveFailed);
            return false;
        }
    }

    /// <summary>The first line of the text, made safe as a file name.</summary>
    private string SuggestedFileName()
    {
        string first = LabelDocument.NormalizeText(_text.Text).Split((char)10)[0].Trim();
        foreach (char c in Path.GetInvalidFileNameChars())
            first = first.Replace(c.ToString(), "");
        if (first.Length > 40) first = first[..40].Trim();
        return first.Length > 0 ? first : Strings.Untitled;
    }

    private string SuggestedFolder()
    {
        string? recent = _currentFile ?? _settings.RecentFiles.FirstOrDefault();
        string? folder = recent is null ? null : Path.GetDirectoryName(recent);
        return folder is not null && Directory.Exists(folder)
            ? folder
            : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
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

    /// <summary>The .label file being dragged onto the window, if it is one.</summary>
    private static string? DraggedLabelFile(DragEventArgs e) =>
        e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files
        && files[0].EndsWith(LabelDocument.FileExtension, StringComparison.OrdinalIgnoreCase)
            ? files[0]
            : null;

    private void WireEvents()
    {
        void Changed()
        {
            if (_loading) return;
            UpdatePreview();
            UpdateTitle();
        }

        _text.TextChanged += (_, _) => Changed();
        _codeType.SelectedIndexChanged += (_, _) => { UpdateCodeField(); UpdateCards(); Changed(); };
        _codeData.TextChanged += (_, _) => { UpdateCards(); Changed(); };
        _counterStart.ValueChanged += (_, _) => Changed();
        _pictureDither.CheckedChanged += (_, _) => Changed();
        _text.Enter += (_, _) => _insertTarget = _text;
        _codeData.Enter += (_, _) => _insertTarget = _codeData;
        _font.SelectedIndexChanged += (_, _) => Changed();
        foreach (var n in new[] { _widthMm, _heightMm, _fontSize, _padding })
            n.ValueChanged += (_, _) => Changed();
        foreach (var t in new[] { _bold, _border, _rotate, _invert })
            t.Changed += Changed;
        _hAlign.Changed += Changed;
        _vAlign.Changed += Changed;
        _autoFit.Changed += () => { _fontSize.Enabled = !_autoFit.Checked; Changed(); };
        _showDots.Changed += LayoutPreview; // whole pixels per dot change the scale
        _size.SelectedIndexChanged += (_, _) => { if (!_loading) { ApplySizeChoice(); UpdateTitle(); } };
        _offsetX.ValueChanged += (_, _) => { if (!_loading) { _settings.LabelOffsetMm = _offsetX.Value; _settings.Save(); } };
        _density.ValueChanged += (_, _) => { if (!_loading) { _settings.Density = (int)_density.Value; _settings.Save(); } };
        _printer.SelectedIndexChanged += async (_, _) =>
        {
            _density.Enabled = PrintsDirect;
            UpdateConnectionLabel();
            if (_loading) return;
            // Another printer: show its state straight away, not the last one's.
            _firmware = null;
            _quietUntil = DateTime.MinValue;
            ShowState(new PrinterState(PrinterPower.Unknown));
            // A Bluetooth printer refuses a new connection for a moment after the last one closed
            // (e.g. the connect dialog's test): give it that moment.
            if (CurrentPort.IsBluetooth) await Task.Delay(800);
            await RefreshPrinterState();
        };

        _preview.Paint += PaintPreview;
        _preview.Resize += (_, _) => _preview.Invalidate(); // the label is centred

        // Drop a .label file anywhere on the window to open it.
        AllowDrop = _text.AllowDrop = _preview.AllowDrop = true;
        foreach (var c in new Control[] { this, _text, _preview })
        {
            c.DragEnter += (_, e) => e.Effect = DraggedLabelFile(e) is null ? DragDropEffects.None : DragDropEffects.Copy;
            c.DragDrop += (_, e) => { if (DraggedLabelFile(e) is string f && ConfirmDiscard()) OpenFile(f); };
        }

        _statusTimer.Tick += async (_, _) =>
        {
            // Over Bluetooth every check is a new radio connection, which costs the printer battery:
            // every fourth tick (16 s) is enough there.
            if (CurrentPort.IsBluetooth && ++_bluetoothTicks % 4 != 0) return;
            await RefreshPrinterState();
        };
        Shown += async (_, _) =>
        {
            _text.Focus();
            if (_openAtStart is not null && ConfirmDiscard()) OpenFile(_openAtStart);
            await RefreshPrinterState();
            _statusTimer.Start();
        };
        FormClosing += (_, e) =>
        {
#if DEBUG
            if (_snapshotRun) { _statusTimer.Stop(); return; } // a debug snapshot run changes nothing
#endif
            // A label that is not a file yet is kept as the session, so only files are asked about.
            if (!ReopenWindow && IsModified)
            {
                var answer = MessageDialog.AskSave(this, DocumentName);
                if (answer == DialogResult.Cancel || (answer == DialogResult.Yes && !Save()))
                {
                    e.Cancel = true;
                    return;
                }
                _discardOnClose = answer == DialogResult.No;
            }
            _statusTimer.Stop();
            SaveSettings();
        };
    }

    /// <summary>The frame: a title bar in the bars' colour, so title, menu and toolbars read as one area.</summary>
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        WindowStyling.StyleFrame(this, Theme.Surface);
    }

    private void ApplySizeChoice()
    {
        if (_size.SelectedItem is not SizeChoice s) return;
        foreach (var item in _customSizeItems)
            item.Visible = s.IsCustom;
        if (!s.IsCustom)
        {
            _loading = true;
            _widthMm.Value = Math.Clamp((decimal)Math.Round(s.WidthMm, 1), _widthMm.Minimum, _widthMm.Maximum);
            _heightMm.Value = Math.Clamp((decimal)Math.Round(s.HeightMm, 1), _heightMm.Minimum, _heightMm.Maximum);
            _loading = false;
        }
        UpdatePreview();
    }

    /// <summary>
    /// The label as it will print: variables filled in for the given copy's counter, moment and list row
    /// (by default: the previewed row's first copy, now).
    /// </summary>
    private LabelContent CurrentContent(int? counter = null, DateTime? now = null,
        IReadOnlyDictionary<string, string>? row = null)
    {
        // The preview shows the row being browsed, numbered as that row's first copy will be.
        int nr = counter ?? (int)_counterStart.Value + _dataRow * (int)_copies.Value;
        var when = now ?? DateTime.Now;
        row ??= PreviewRow;
        return RawContent() with
        {
            Text = LabelVariables.Expand(LabelDocument.NormalizeText(_text.Text), when, nr, fields: row),
            CodeData = LabelVariables.Expand(_codeData.Text, when, nr, fields: row),
        };
    }

    /// <summary>True if the text or the code has {counter}, so every copy is different.</summary>
    private bool UsesCounter => LabelVariables.UsesCounter(_text.Text) || LabelVariables.UsesCounter(_codeData.Text);

    /// <summary>The label settings as typed, variables not yet filled in.</summary>
    private LabelContent RawContent() => new(
        Text: _text.Text.Replace("\r\n", "\n"),
        FontFamily: _font.SelectedItem as string ?? "Arial",
        Bold: _bold.Checked,
        FontSizePt: (float)_fontSize.Value,
        AutoFit: _autoFit.Checked,
        HAlign: (StringAlignment)_hAlign.Selected,
        VAlign: (StringAlignment)_vAlign.Selected,
        PaddingMm: (float)_padding.Value,
        Border: _border.Checked,
        Invert: _invert.Checked,
        Rotate90: _rotate.Checked,
        CodeType: SelectedCodeType,
        CodeData: _codeData.Text,
        Picture: _picture,
        Dither: _pictureDither.Checked);

    // ---------- preview ----------

    private void UpdatePreview()
    {
        if (_font.SelectedItem is null) return;
        var old = _label;
        _label = LabelRenderer.Render((float)_widthMm.Value, (float)_heightMm.Value, CurrentContent(), out _codeProblemText);
        old?.Dispose();
        _counterStart.Enabled = UsesCounter;
        _codeProblem.Text = _codeProblemText ?? "";
        _codeProblem.Visible = _codeProblemText is not null;
        _sizeLabel.Text = string.Format(Strings.SizeStatus, _widthMm.Value.ToString("0.#"), _heightMm.Value.ToString("0.#"),
            _label.Width, _label.Height);
        LayoutPreview(); // the label's size may have changed
    }

    // ---------- printer status ----------

    /// <summary>Asks the printer over USB whether it is on, and shows the answer in the status bar.</summary>
    private async Task<PrinterState?> RefreshPrinterState()
    {
        if (DateTime.UtcNow < _quietUntil || !await _usb.WaitAsync(0)) return null;
        try
        {
            var port = CurrentPort;
            var state = await PrinterStatus.QueryAsync(port);
            if (port != CurrentPort) return null; // the printer was changed meanwhile: this answer is stale
            if (IsDisposed) return state;
            ShowState(state);
            return state;
        }
        catch (Exception ex)
        {
            ShowState(new PrinterState(PrinterPower.Unknown, Detail: ex.Message));
            return null;
        }
        finally
        {
            _usb.Release();
        }
    }

    private void ShowState(PrinterState state)
    {
        // The pill: one short word and a colour; the full description in its tooltip.
        var (word, color) = state.Power switch
        {
            PrinterPower.On when state.CoverOpen == true => (Strings.PillLidOpen, Theme.Caution),
            PrinterPower.On when state.PaperOk == false => (Strings.PillNoLabels, Theme.Caution),
            PrinterPower.On => (Strings.PillReady, Theme.Success),
            PrinterPower.Off => (Strings.PillOff, Theme.Critical),
            _ => (Strings.PillUnknown, Theme.TextSecondary),
        };
        _stateLabel.Text = word;
        _stateLabel.PillColor = color;
        _stateLabel.ToolTipText = state.ToString();

        // The battery, while the printer is on and says its level: the icon fills with the charge, red when low.
        _batteryLabel.Visible = state is { Power: PrinterPower.On, BatteryPercent: not null };
        if (state is { Power: PrinterPower.On, BatteryPercent: int percent })
        {
            var oldBattery = _batteryLabel.Image;
            bool low = percent < 15;
            _batteryLabel.Image = _icons.Glyph(Icons.Battery(percent), low ? Theme.Critical : Theme.TextSecondary);
            oldBattery?.Dispose();
            _batteryLabel.Text = $"{percent} %";
            _batteryLabel.ForeColor = low ? Theme.Critical : Theme.TextSecondary;
        }
        UpdateConnectionLabel();

        if (state.Firmware is not null) _firmware = state.Firmware;
        _firmwareLabel.Text = _firmware is null ? "" : string.Format(Strings.FirmwareStatus, _firmware);
        _firmwareLabel.Visible = _firmware is not null;
    }

    /// <summary>The status bar's connection field: an icon and a word for how the app reaches the printer.</summary>
    private void UpdateConnectionLabel()
    {
        var (glyph, text) = _printer.SelectedItem is BluetoothChoice ? (Icons.Bluetooth, Strings.ConnBluetooth)
            : _printer.SelectedIndex == 0 ? (Icons.Usb, Strings.ConnUsb)
            : (Icons.Print, Strings.ConnWindows);
        if (_connectionLabel.Text == text) return;
        var old = _connectionLabel.Image;
        _connectionLabel.Image = _icons.Glyph(glyph, Theme.TextSecondary);
        old?.Dispose();
        _connectionLabel.Text = text;
        _connectionLabel.ForeColor = Theme.TextSecondary;
    }

    /// <summary>Checks the printer before sending a job. Returns false if the user should act first.</summary>
    private async Task<bool> ReadyToPrint()
    {
        _quietUntil = DateTime.MinValue;
        await _usb.WaitAsync();   // wait for a status query in flight
        _usb.Release();
        var state = await RefreshPrinterState();

        // Hold off status queries while Windows sends the job, so they never mix with label data.
        _quietUntil = DateTime.UtcNow.AddSeconds(20);

        if (state?.Power == PrinterPower.Off)
        {
            _quietUntil = DateTime.MinValue;
            MessageDialog.Warning(this, Strings.PrinterOffText, Strings.PrinterOffTitle);
            return false;
        }
        if (state is { Power: PrinterPower.On, CoverOpen: true })
        {
            _quietUntil = DateTime.MinValue;
            MessageDialog.Warning(this, Strings.LidOpenText, Strings.LidOpenTitle);
            return false;
        }
        if (state is { Power: PrinterPower.On, PaperOk: false })
        {
            if (!MessageDialog.Confirm(this, Strings.NoLabelsText, Strings.NoLabelsTitle, Strings.PrintAnyway, Strings.Cancel,
                    DialogKind.Warning))
            {
                _quietUntil = DateTime.MinValue;
                return false;
            }
        }
        return true; // On, or Unknown (then we just try)
    }

    // ---------- commands ----------

    /// <summary>
    /// Runs a print job (all its checks and questions included) with the print commands disabled and the
    /// busy bar showing, so it cannot be started twice. A press while one runs is ignored.
    /// </summary>
    private async Task RunPrintJob(Func<Task> job)
    {
        if (_printing) return;
        SetPrinting(true);
        try
        {
            await job();
        }
        finally
        {
            SetPrinting(false);
        }
    }

    private void SetPrinting(bool printing)
    {
        _printing = printing;
        foreach (var command in _printCommands) command.Enabled = !printing;
        _printButton.Text = printing ? Strings.Printing : Strings.Print;
        _printProgress.Visible = printing;
        if (printing) ShowBusy(Strings.CheckingPrinter);
        else if (_messageLabel.Text == _busyMessage) _messageLabel.Text = ""; // cancelled or failed: no stale "sending…"
    }

    /// <summary>Shows what a running print job is doing in the status bar.</summary>
    private void ShowBusy(string text) => _messageLabel.Text = _busyMessage = text;

    private Task PrintClicked() => RunPrintJob(PrintLabels);

    /// <summary>Shows every label the job will print; prints if the user chooses to from there.</summary>
    private async Task PreviewClicked()
    {
        if (_printing || _label is null) return;
        // As when printing: the list is read again, so the preview shows its current rows.
        if (_dataFile is not null)
        {
            bool read = ReloadData(showErrors: true);
            UpdateDataSection();
            UpdatePreview();
            if (!read) return;
        }
        bool print;
        using (var dlg = new PrintPreviewDialog(BuildRun()))
            print = dlg.ShowDialog(this) == DialogResult.OK;
        if (print) await PrintClicked();
    }

    /// <summary>
    /// What a print job holds: every label with its variables filled in, all at the same moment so dates
    /// agree; one per copy of each list row, the counter numbered in print order. Used by printing and by
    /// the print preview, so the preview shows exactly what prints.
    /// </summary>
    private PrintRun BuildRun()
    {
        int copies = (int)_copies.Value;
        var rows = _data?.Rows ?? [null!];
        int total = rows.Count * copies;
        var now = DateTime.Now;
        int first = (int)_counterStart.Value;
        IReadOnlyList<LabelContent> contents = _data is not null || UsesCounter
            ? Enumerable.Range(0, total).Select(i => CurrentContent(first + i, now, rows[i / copies])).ToList()
            : [CurrentContent()]; // every copy the same: one label repeated
        return new PrintRun((float)_widthMm.Value, (float)_heightMm.Value, contents, total, copies, rows.Count, first,
            UsesCounter, _data is not null);
    }

    private async Task PrintLabels()
    {
        if (_label is null) return;

        // A list is read again now, so edits made to it since it was opened are printed.
        if (_dataFile is not null)
        {
            bool read = ReloadData(showErrors: true);
            UpdateDataSection();
            UpdatePreview();
            if (!read) return;
            if (_data!.Rows.Count == 0)
            {
                MessageDialog.Warning(this, Strings.DataNoRows, Strings.DataHeader);
                return;
            }
        }

        var run = BuildRun();
        int total = run.Total;

        // A code that cannot be drawn would silently be left out: say so first (the first row it happens in).
        string? problem = _codeProblemText;
        if (_data is not null)
        {
            problem = null;
            for (int r = 0; r < run.Rows && problem is null; r++)
            {
                var content = run.ContentAt(r * run.Copies);
                if (BarcodeEncoder.Encode(content.CodeType, content.CodeData).Error is string error)
                    problem = string.Format(Strings.DataRowProblem, r + 1, error);
            }
        }
        if (problem is not null
            && !MessageDialog.Confirm(this, string.Format(Strings.CodeProblemPrint, problem), Strings.CodeProblemTitle,
                Strings.PrintAnyway, Strings.Cancel, DialogKind.Warning))
            return;

        if (total > 20 && !MessageDialog.Confirm(this, string.Format(Strings.ConfirmManyText, total), Strings.ConfirmManyTitle,
                Strings.Print, Strings.Cancel))
            return;
        if (!await ReadyToPrint()) return;

        // Labels are drawn as the printer job is built, one at a time, off the window's thread.
        if (!await SendToPrinter(total, run.Render, run.WidthMm, run.HeightMm, (float)_offsetX.Value))
            return;

        _messageLabel.Text = string.Format(Strings.SentLabels, total, DateTime.Now.ToString("HH:mm"));
        // Carry on from the next number next time.
        if (UsesCounter)
        {
            // Not an edit to undo: the history just moves along with it.
            _rebasing = true;
            try { _counterStart.Value = Math.Min(_counterStart.Maximum, _counterStart.Value + total); }
            finally { _rebasing = false; }
        }
    }

    private Task CalibrateClicked() => RunPrintJob(async () =>
    {
        if (await ReadyToPrint()) await DoCalibrate();
    });

    /// <summary>
    /// Sends labels to the chosen printer: straight over USB, or through a Windows printer driver.
    /// <paramref name="labelAt"/> draws label i; it runs on a background thread, so the window stays
    /// responsive during a long list, and must not touch controls. Each label is disposed after use.
    /// Shows a message and returns false if it failed.
    /// </summary>
    private async Task<bool> SendToPrinter(int count, Func<int, Bitmap> labelAt, float widthMm, float heightMm, float offsetMm)
    {
        ShowBusy(string.Format(CurrentPort.IsBluetooth && PrintsDirect ? Strings.SendingLabelsBluetooth : Strings.SendingLabels, count));
        UseWaitCursor = true;
        try
        {
            if (PrintsDirect)
            {
                // Holding the USB lock while sending: status queries can never land inside label data.
                await _usb.WaitAsync();
                try
                {
                    // Read here: the job is built off the window's thread.
                    byte density = (byte)_density.Value;
                    var port = CurrentPort;
                    await Task.Run(() => DirectPrinter.PrintAsync(count, labelAt, widthMm, heightMm, offsetMm, density: density, port: port));
                }
                finally
                {
                    _usb.Release();
                    _quietUntil = DateTime.MinValue; // no pause needed after a direct print
                }
            }
            else if (_printer.SelectedItem is string printer)
            {
                await Task.Run(() => LabelPrintService.Print(printer, count, labelAt, widthMm, heightMm, offsetMm));
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            MessageDialog.Error(this, ex.Message, Strings.PrintFailed);
            return false;
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    /// <summary>Prints a millimetre ruler, then asks where the label's edges fell on it.</summary>
    private async Task DoCalibrate()
    {
        float height = (float)_heightMm.Value;
        if (!await SendToPrinter(1, _ => LabelRenderer.RenderCalibration(LabelPrintService.HeadWidthMm, height),
                LabelPrintService.HeadWidthMm, height, 0))
            return;

        using var dlg = new CalibrationDialog((float)_widthMm.Value);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _offsetX.Value = Math.Clamp(dlg.OffsetMm, _offsetX.Minimum, _offsetX.Maximum); // also saves
            _messageLabel.Text = string.Format(Strings.OffsetSaved, _offsetX.Value.ToString("+0.0;-0.0;0"));
        }
    }

    private void ShowAbout()
    {
        string fw = _firmware ?? Strings.AboutFirmwareUnknown;
        string version = Application.ProductVersion.Split('+')[0]; // drop the source revision suffix
        MessageDialog.Info(this, string.Format(Strings.AboutText, fw, @"%APPDATA%\LabelPrinter\settings.json", version),
            Strings.MenuAbout.Replace("&", ""));
    }
}
