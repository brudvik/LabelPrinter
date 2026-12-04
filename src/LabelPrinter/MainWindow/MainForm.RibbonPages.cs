namespace LabelPrinter;

/// <summary>
/// The ribbon's Design, Printer and View tabs: the label's size, margin and switches and arranging what is
/// on it; the printer, its settings and copies; zoom, what the preview shows, language, look and help.
/// </summary>
public sealed partial class MainForm
{
    private void BuildDesignPage(RibbonPage page)
    {
        page.AddGroup(Strings.GroupLabel, [
            new ToolStripLabel(Strings.Format), _size, .. _customSizeItems,
            new ToolStripLabel(Strings.Margin), Host(_padding, 56, Strings.MarginTip),
            _border.Button, _invert.Button, _rotate.Button,
        ]);
        page.AddGroup(Strings.GroupArrange,
            BigMenu(Strings.MenuOrder, Icons.ToFront, OrderItems(shortcuts: true)),
            BigMenu(Strings.MenuGroup, Icons.Layers, GroupItems(shortcuts: true)),
            BigMenu(Strings.MenuAlign, Icons.ObjectLeft, AlignItems()),
            BigMenu(Strings.MenuTurn, Icons.Rotate, TurnItems(shortcuts: true)),
            AutoArrangeButton());
    }

    private void BuildPrinterPage(RibbonPage page)
    {
        var bluetooth = SmallButton(Strings.BtButtonTip, Icons.Bluetooth, ConnectBluetooth);
        var refresh = SmallButton(Strings.MenuRefreshStatus, Icons.Refresh, async () =>
        {
            _quietUntil = DateTime.MinValue;
            await RefreshPrinterState();
        });
        Shortcut(Keys.F5, refresh);
        page.AddGroup(Strings.GroupPrinter, new ToolStripLabel(Strings.Printer), _printer, bluetooth, BuildPrinterSettingsButton(), refresh);

        var preview = SmallButton(Strings.MenuPreview, Icons.Preview, async () => await PreviewClicked(), withText: true);
        var calibrate = SmallButton(Strings.MenuPrintCalibration, Icons.Ruler, async () => await CalibrateClicked(), withText: true);
        var reprint = SmallButton(Strings.MenuReprint, Icons.Reprint, async () => await ReprintClicked(), withText: true);
        _printCommands.AddRange([preview, reprint, calibrate]);
        page.AddGroup(Strings.GroupPrint, PrintButton(), preview, reprint, calibrate);
        page.AddGroup(Strings.GroupCopies, new ToolStripLabel(Strings.CounterStart), Host(_counterStart, 64, Strings.CounterStartTip));
        // Printing for other programs: the job list, and how jobs come in.
        page.AddGroup(Strings.JobsTitle, BigButton(Strings.JobsTitle, Icons.Jobs, ShowJobs, Strings.JobsTip),
            SmallButton(Strings.AutoTitle, Icons.Settings, ShowAutomationSettings, withText: true));
    }

    private void BuildViewPage(RibbonPage page)
    {
        var zoomIn = SmallButton(Strings.ZoomIn + " (Ctrl++)", Icons.ZoomIn, () => StepZoom(+1));
        var zoomOut = SmallButton(Strings.ZoomOut + " (Ctrl+−)", Icons.ZoomOut, () => StepZoom(-1));
        var fit = SmallButton(Strings.ZoomFit, Icons.ZoomFit, () => SetZoom(null), withText: true);
        var actual = SmallButton(Strings.ZoomActual, Icons.Search, () => SetZoom(1f), withText: true);
        Shortcut(Keys.Control | Keys.Oemplus, zoomIn);
        Shortcut(Keys.Control | Keys.Add, zoomIn);
        Shortcut(Keys.Control | Keys.OemMinus, zoomOut);
        Shortcut(Keys.Control | Keys.Subtract, zoomOut);
        Shortcut(Keys.Control | Keys.D0, fit);
        Shortcut(Keys.Control | Keys.D1, actual);
        page.AddGroup(Strings.GroupZoom, zoomIn, zoomOut, fit, actual);
        page.AddGroup(Strings.GroupShow, _showRulers.Button, _snapGrid.Button, _showDots.Button);
        page.AddGroup(Strings.GroupLook, SmallMenu(Strings.MenuLanguage.Replace("&", ""), Icons.Language, [.. BuildLanguageMenu().DropDownItems.Cast<ToolStripItem>()]),
            SmallMenu(Strings.MenuTheme.Replace("&", ""), Icons.Invert, [.. BuildThemeMenu().DropDownItems.Cast<ToolStripItem>()]));
        page.AddGroup(Strings.GroupHelp, SmallButton(Strings.MenuAbout.Replace("&", ""), Icons.Info, ShowAbout, withText: true));
    }
}
