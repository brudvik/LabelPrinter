namespace LabelPrinter;

/// <summary>
/// What happens when: every control's change is wired here to the preview, the title and undo, and the
/// window's own events (loading, closing, dropped files, the status timer).
/// </summary>
public sealed partial class MainForm
{
    private void WireEvents()
    {
        void Changed()
        {
            if (_loading) return;
            UpdatePreview();
            UpdateTitle();
        }

        WireMultiEdit(); // first: the other chosen texts change before the label is redrawn
        _text.TextChanged += (_, _) => Changed();
        _codeType.SelectedIndexChanged += (_, _) => { UpdateCodeField(); UpdateCards(); Changed(); };
        _codeData.TextChanged += (_, _) => { UpdateCards(); Changed(); };
        _counterStart.ValueChanged += (_, _) => Changed();
        _pictureDither.CheckedChanged += (_, _) => Changed();
        _text.Enter += (_, _) => _insertTarget = _text;
        _codeData.Enter += (_, _) => _insertTarget = _codeData;
        _font.SelectedIndexChanged += (_, _) => Changed();
        foreach (var n in new[] { _widthMm, _heightMm, _fontSize, _padding, _lineSpacing, _letterSpacing, _pictureBrightness })
            n.ValueChanged += (_, _) => Changed();
        foreach (var t in new[] { _bold, _italic, _underline, _border, _rotate, _invert, _textOnBlack })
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
            ApplyPrinterModel();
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
        BuildCanvasCorner(); // painted after the preview
        _preview.Resize += (_, _) => _preview.Invalidate(); // the label is centred

        // Drop a .label file anywhere on the window to open it.
        AllowDrop = _text.AllowDrop = _preview.AllowDrop = true;
        foreach (var c in new Control[] { this, _text, _preview })
        {
            c.DragEnter += (_, e) => e.Effect = DraggedLabelFile(e) is null ? DragDropEffects.None : DragDropEffects.Copy;
            c.DragDrop += (_, e) => { if (DraggedLabelFile(e) is string f) OpenFile(f); };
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
            if (_openAtStart is not null) OpenFile(_openAtStart);
            SingleInstance.Current?.SetReceiver(file => { if (IsHandleCreated && !IsDisposed) BeginInvoke(() => OpenFromOtherStart(file)); });
            StartAutomation();
            _ = CheckForUpdatesQuietly(); // in the background; never in the way of the printer's status
            await RefreshPrinterState();
            _statusTimer.Start();
        };
        FormClosing += (_, e) =>
        {
#if DEBUG
            if (_snapshotRun) { _statusTimer.Stop(); return; } // a debug snapshot run changes nothing
#endif
            if (HideToTray(e)) return; // taking jobs: beside the clock, not ended
            // A label that is not a file yet is kept with the tabs, so only files are asked about.
            if (!ReopenWindow)
            {
                if (!ConfirmCloseAll())
                {
                    e.Cancel = true;
                    return;
                }
                _discardOnClose = _slots[_activeSlot].Discard;
            }
            _statusTimer.Stop();
            SingleInstance.Current?.SetReceiver(null); // what comes now waits for the next window, or is dropped
            StopAutomation();
            StopAutosave();
            SaveSettings();
        };
    }
}
