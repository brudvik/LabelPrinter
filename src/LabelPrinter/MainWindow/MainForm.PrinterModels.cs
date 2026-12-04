namespace LabelPrinter;

/// <summary>
/// The part of the main window that knows what kind of printer is chosen (see <see cref="PrinterModel"/>): how
/// wide it prints, where the label lies on its head and which label sizes are offered. Each printer in the list
/// has its own model, chosen in the printer settings (the gear) and remembered; one never chosen is guessed
/// from how it is reached and its name.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>How a model measured from a Windows driver is stored.</summary>
    private const string DriverModelKey = "driver";

    private ToolStripMenuItem? _modelMenu; // Printer model › in the printer settings
    private readonly Dictionary<string, PrinterModel> _driverModels = []; // measured once per Windows printer

    /// <summary>How the chosen printer is stored in the settings: "usb", "bt:" and its address, or a Windows printer's name.</summary>
    private string PrinterKey => _printer.SelectedItem switch
    {
        BluetoothChoice b => b.Key,
        _ when _printer.SelectedIndex == 0 => DirectUsbKey,
        string windowsPrinter => windowsPrinter,
        _ => DirectUsbKey,
    };

    /// <summary>The chosen printer's model: as chosen for it, or guessed.</summary>
    private PrinterModel CurrentModel => ModelFor(PrinterKey, _settings.PrinterModels.GetValueOrDefault(PrinterKey));

    /// <summary>
    /// The model stored as <paramref name="chosen"/> for a printer, or a guess: USB and Bluetooth are the M110
    /// family (an M110 unless chosen otherwise); a Windows printer named after a known model is that model;
    /// any other is measured from its driver.
    /// </summary>
    private PrinterModel ModelFor(string printerKey, string? chosen)
    {
        bool windows = printerKey != DirectUsbKey && !printerKey.StartsWith(BluetoothKeyPrefix, StringComparison.Ordinal);
        if (PrinterModel.Find(chosen) is { } known) return known;
        if (!windows) return PrinterModel.M110;
        if (chosen != DriverModelKey)
        {
            string name = printerKey.ToUpperInvariant();
            if (name.Contains("M110")) return PrinterModel.M110;
            if (name.Contains("M120")) return PrinterModel.M120;
            if (name.Contains("M220") || name.Contains("M221")) return PrinterModel.M220;
        }
        if (!_driverModels.TryGetValue(printerKey, out var measured))
            _driverModels[printerKey] = measured = PrinterModel.FromDriver(printerKey, LabelPrintService.PaperSizesMm(printerKey));
        return measured;
    }

    /// <summary>
    /// "Printer model ›" in the printer settings: a menu of the known models (and, for a Windows printer, its
    /// driver), the chosen one ticked. A menu rather than a drop-down list: a list opened inside the settings
    /// panel would close the panel when clicked.
    /// </summary>
    private ToolStripMenuItem BuildModelMenu()
    {
        _modelMenu = new ToolStripMenuItem(Strings.PrinterModel, _icons.Glyph(Icons.Print));
        _modelMenu.DropDown.Font = Font;
        return _modelMenu;
    }

    /// <summary>The model list for the chosen printer, the current one ticked.</summary>
    private void FillModelMenu(PrinterModel model)
    {
        if (_modelMenu is null) return;
        var choices = PrinterModel.Known.Select(m => (m.Key, Name: m.Tested ? m.Name : string.Format(Strings.ModelUntested, m.Name))).ToList();
        if (!PrintsDirect) choices.Add((DriverModelKey, Strings.ModelFromDriver));
        string current = model.Placement == HeadPlacement.Page ? DriverModelKey : model.Key;
        _modelMenu.DropDownItems.Clear();
        foreach (var (key, name) in choices)
            _modelMenu.DropDownItems.Add(new ToolStripMenuItem(name, null, (_, _) =>
            {
                _settings.PrinterModels[PrinterKey] = key;
                _settings.Save();
                ApplyPrinterModel();
            }) { Checked = key == current });
        _modelMenu.Text = $"{Strings.PrinterModel}: {(model.Placement == HeadPlacement.Page ? Strings.ModelFromDriver : model.Name)}";
    }

    /// <summary>
    /// Fits the window to the chosen printer's model: its list of models to choose from, the widest label,
    /// the label sizes; and says when the model has not been tried with this app.
    /// </summary>
    private void ApplyPrinterModel()
    {
        var model = CurrentModel;
        bool wasLoading = _loading;
        _loading = true;
        try
        {
            FillModelMenu(model);

            _widthMm.Maximum = (decimal)model.HeadWidthMm;
            LoadSizes(model);
        }
        finally { _loading = wasLoading; }
        if (!model.Tested && !wasLoading)
            _messageLabel.Text = string.Format(Strings.ModelUntestedNote, model.Name);
        if (!wasLoading) ApplySizeChoice();
    }
}
