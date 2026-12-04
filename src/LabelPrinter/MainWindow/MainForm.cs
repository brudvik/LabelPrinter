namespace LabelPrinter;

/// <summary>
/// The app's one window: toolbars for the printer and the text, the text column (cards for text, code,
/// picture and list) on the left, and the label's preview on the right.
/// <para>
/// The class is split over several files in this folder, one per area, each a few hundred lines at most:
/// <c>MainForm.Menu.cs</c>, <c>.Toolbars.cs</c>, <c>.ToolbarCommands.cs</c>, <c>.Cards.cs</c>, <c>.Picture.cs</c>,
/// <c>.DataList.cs</c>, <c>.Preview.cs</c>, <c>.Content.cs</c>, <c>.Document.cs</c>, <c>.Files.cs</c>,
/// <c>.Printers.cs</c>, <c>.Settings.cs</c>, <c>.Status.cs</c>, <c>.Printing.cs</c>, <c>.Templates.cs</c>, <c>.Events.cs</c> and (debug
/// builds) <c>.Snapshots.cs</c>. This file holds what the whole window shares: construction, the label
/// text box, and sizes that follow the screen's scaling.
/// </para>
/// </summary>
public sealed partial class MainForm : Form
{
    /// <summary>Debug builds: draws the window to files when asked to (see MainForm.Snapshots.cs).</summary>
    partial void StartSnapshots();

#if DEBUG
    /// <summary>Set while debug snapshots run: closing then leaves the saved settings untouched.</summary>
    private bool _snapshotRun;
#endif

    private readonly Icons _icons;
    private readonly int _iconPx;
    private readonly AppSettings _settings = AppSettings.Load();

    private readonly TextBox _text = new()
    {
        Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.None, Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None, Font = Theme.UiFont(12f), // grows with Windows' text size like the rest
    };

    private readonly LabelCanvas _preview = new();  // the canvas the label is drawn on and worked on (MainForm.Preview.cs, .Canvas.cs)
    private readonly SplitContainer _split = new() { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, SplitterWidth = 5 };

    /// <summary>Set when the user picked another language or appearance: Program opens the window again.</summary>
    public bool ReopenWindow { get; private set; }

    private Bitmap? _label;
    private bool _loading = true;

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
        _italic = new Toggle(Strings.Italic, _icons, Icons.Italic, Keys.Control | Keys.I);
        _underline = new Toggle(Strings.Underline, _icons, Icons.Underline, Keys.Control | Keys.U);
        _textOnBlack = new Toggle(Strings.TextOnBlack, _icons, Icons.TextOnBlack);
        _border = new Toggle(Strings.Border, _icons, Icons.Square);
        _rotate = new Toggle(Strings.Rotate, _icons, Icons.Rotate);
        _invert = new Toggle(Strings.Invert, _icons, Icons.Invert);
        _showDots = new Toggle(Strings.ShowDots, _icons, Icons.Grid);
        _snapGrid = new Toggle(Strings.SnapGrid, _icons, Icons.Table);
        _showRulers = new Toggle(Strings.ShowRulers, _icons, Icons.Ruler);
        _hAlign = new Choice([Strings.AlignLeft, Strings.AlignCenter, Strings.AlignRight], _icons,
            [Icons.AlignLeft, Icons.AlignCenter, Icons.AlignRight]);
        _vAlign = new Choice([Strings.AlignTop, Strings.AlignMiddle, Strings.AlignBottom], _icons,
            [Icons.AlignTop, Icons.AlignMiddle, Icons.AlignBottom]);

        foreach (var field in new[] { _printer, _size, _font })
            field.Fit(Font, DeviceDpi / 96f, Theme.TextScale);

        var statusStrip = BuildStatusBar();
        BuildCustomSizeItems();
        var ribbon = BuildRibbon();
        BuildBody();

        // Docking: the fill area first, then the bars from the inside out.
        Controls.Add(_split);
        Controls.Add(ribbon);
        Controls.Add(statusStrip);
        MainMenuStrip = ribbon.Tabs;
        TakeShortcuts(StripsIn(ribbon));
        _keyTips = new KeyTips(this, ribbon); // unhooks itself when the window closes

        LoadPrinters();
        LoadFonts();
        LoadSizes();
        ApplySettings();
        UpdateConnectionLabel(); // the printer from last time is chosen now
        ResetUndo(); // the label from last time is where undo starts
        WireEvents();
        WireCanvas();
        WireCanvasMenu();
        WireClipboard();

        _loading = false;
        ApplySizeChoice();
        UpdateTitle();
        StartSnapshots();
        StartAutosave();
    }

    private Size IconSize => new(_iconPx, _iconPx);

    /// <summary>A length at 100 % display scaling in pixels at the window's scaling.</summary>
    private int Px(int logical) => (int)Math.Round(logical * DeviceDpi / 96f);

    /// <summary>A width that holds text (a number field, a list), grown with Windows' text size setting too.</summary>
    private int Tx(int logical) => (int)Math.Round(logical * DeviceDpi / 96f * Theme.TextScale);

    /// <summary>The frame: a title bar in the bars' colour, so title, menu and toolbars read as one area.</summary>
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        WindowStyling.StyleFrame(this, Theme.Surface);
    }
}
