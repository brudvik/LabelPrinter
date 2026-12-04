namespace LabelPrinter;

/// <summary>
/// The status bar and the printer's live state: asking the printer how it is (every few seconds, less
/// often over Bluetooth) and showing the answer as a pill, the connection and the battery.
/// </summary>
public sealed partial class MainForm
{
    private readonly StatusPill _stateLabel = new() { Text = Strings.PillChecking, ToolTipText = Strings.CheckingPrinter };
    private readonly ToolStripStatusLabel _connectionLabel = new() { ToolTipText = Strings.ConnTip };
    private readonly ToolStripStatusLabel _batteryLabel = new() { ToolTipText = Strings.BatteryTip, Visible = false, Margin = new Padding(8, 3, 0, 2) };
    private readonly ToolStripStatusLabel _firmwareLabel = new() { ForeColor = Theme.TextSecondary };
    private readonly ToolStripStatusLabel _messageLabel = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };

    private readonly ToolStripStatusLabel _sizeLabel = new() { ForeColor = Theme.TextSecondary };

    private string? _firmware;
    private readonly System.Windows.Forms.Timer _statusTimer = new() { Interval = 4000 };
    private readonly SemaphoreSlim _usb = new(1, 1);   // one conversation with the printer at a time
    private DateTime _quietUntil = DateTime.MinValue;   // no status queries while a job is being sent
    private int _bluetoothTicks;                        // counts status timer ticks, to poll Bluetooth less often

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
            new ToolStripSeparator(), _messageLabel, _printProgress, _listStatusSeparator, _listStatus, _jobsSeparator, _jobsStatus, new ToolStripSeparator(), _sizeLabel]);
        BuildListStatus();
        UpdateConnectionLabel();
        return strip;
    }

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
}
