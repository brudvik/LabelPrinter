namespace LabelPrinter;

/// <summary>
/// The printer list: direct USB, paired Bluetooth printers and Windows printers, how each is stored in
/// the settings, and connecting a new Bluetooth printer.
/// </summary>
public sealed partial class MainForm
{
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
}
