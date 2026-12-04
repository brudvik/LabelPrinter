namespace LabelPrinter;

/// <summary>
/// Finds Bluetooth printers, and pairs with and tests the one the user picks.
/// On OK, <see cref="Chosen"/> is a printer that answered.
/// </summary>
public sealed class BluetoothDialog : AppDialog
{
    // FormattingEnabled: without it the Format event below is never raised and records show as raw text.
    private readonly ListBox _list = new() { IntegralHeight = false, BorderStyle = BorderStyle.None, FormattingEnabled = true, DrawMode = DrawMode.OwnerDrawFixed };
    private readonly Label _status = new() { AutoSize = true, ForeColor = Theme.TextSecondary };
    private readonly Button _connect;
    private readonly Button _search;
    private readonly CancellationTokenSource _closing = new();
    private bool _busy;       // pairing or testing a printer
    private bool _searching;  // the search for unpaired printers is running

    /// <summary>The printer that was paired and answered, once the dialog closes with OK.</summary>
    public BluetoothPrinterInfo? Chosen { get; private set; }

    public BluetoothDialog() : base(Strings.BtTitle)
    {
        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Margin = Padding.Empty };
        layout.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(S(400), 0), Margin = new Padding(0, 0, 0, S(10)), Text = Strings.BtIntro,
        });
        _list.Size = new Size(S(400), S(160));
        _list.BackColor = Theme.Card;
        _list.ForeColor = Theme.Text;
        // Rows as in Windows 11's device list: icon, name, and below it the address and whether it is paired.
        _list.ItemHeight = Math.Max(S(52), 2 * Font.Height + S(16));
        var bluetoothIcon = Icons.Render(Icons.Bluetooth, S(20), Theme.Text);
        _list.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || _list.Items[e.Index] is not BluetoothPrinterInfo p) return;
            var g = e.Graphics;
            using (var back = new SolidBrush(Theme.Card)) g.FillRectangle(back, e.Bounds);
            var row = RectangleF.Inflate(e.Bounds, 0, -S(2));
            bool selected = (e.State & DrawItemState.Selected) != 0;
            if (selected)
            {
                Theme.FillRounded(g, Theme.Checked, row, S(6));
                float barH = row.Height * 0.4f;
                Theme.FillRounded(g, Theme.Accent, new RectangleF(row.X, row.Y + (row.Height - barH) / 2, S(3), barH), S(2));
            }
            g.DrawImage(bluetoothIcon, e.Bounds.X + S(14), e.Bounds.Y + (e.Bounds.Height - bluetoothIcon.Height) / 2);
            int x = e.Bounds.X + S(14) + bluetoothIcon.Width + S(12);
            var flags = TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            int lineH = Font.Height, top = e.Bounds.Y + (e.Bounds.Height - 2 * lineH) / 2;
            TextRenderer.DrawText(g, p.Name, Font, new Rectangle(x, top, e.Bounds.Right - x - S(8), lineH), Theme.Text, flags);
            string detail = $"{BluetoothPrinters.FormatAddress(p.Address)} · {(p.Paired ? Strings.BtPairedState : Strings.BtNotPairedState)}";
            TextRenderer.DrawText(g, detail, Font, new Rectangle(x, top + lineH, e.Bounds.Right - x - S(8), lineH), Theme.TextSecondary, flags);
        };
        _list.Format += (_, e) => e.Value = e.ListItem is BluetoothPrinterInfo p
            ? p.Paired ? string.Format(Strings.BtPairedItem, p.Name) : p.Name
            : e.Value;
        layout.Controls.Add(_list);
        _status.Margin = new Padding(0, S(8), 0, 0);
        _status.MaximumSize = new Size(S(400), 0);
        layout.Controls.Add(_status);
        SetContent(layout);

        _connect = AddButton(Strings.BtConnect, DialogResult.OK);
        _connect.DialogResult = DialogResult.None; // closes only after pairing and a test succeed
        _connect.Click += async (_, _) => await ConnectAsync();
        _search = AddButton(Strings.BtSearchAgain, DialogResult.None);
        _search.Click += async (_, _) => await SearchAsync();
        AddButton(Strings.Cancel, DialogResult.Cancel);

        _list.SelectedIndexChanged += (_, _) => UpdateButtons();
        _list.DoubleClick += async (_, _) => { if (_connect.Enabled) await ConnectAsync(); };
        Shown += async (_, _) => await SearchAsync();
        FormClosing += (_, e) =>
        {
            if ((_busy || _searching) && DialogResult != DialogResult.OK) _closing.Cancel(); // stop a search or pairing in progress
        };
    }

    /// <summary>
    /// Lists paired printers at once, then searches for unpaired ones nearby, which takes Windows about half
    /// a minute. A paired printer can be connected while the search goes on.
    /// </summary>
    private async Task SearchAsync()
    {
        _searching = true;
        _list.Items.Clear();
        SetBusy(false, Strings.BtSearching);
        try
        {
            foreach (var p in await BluetoothPrinters.FindAsync(paired: true, _closing.Token)) _list.Items.Add(p);
            if (_list.Items.Count > 0) _list.SelectedIndex = 0;
            SetBusy(false, Strings.BtSearching);

            foreach (var p in await BluetoothPrinters.FindAsync(paired: false, _closing.Token))
                if (!_list.Items.Cast<BluetoothPrinterInfo>().Any(i => i.Address == p.Address)) _list.Items.Add(p);
            if (_list.SelectedIndex < 0 && _list.Items.Count > 0) _list.SelectedIndex = 0;
            _searching = false;
            SetBusy(_busy, _busy ? _status.Text : _list.Items.Count == 0 ? Strings.BtNoneFound : "");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            // Bluetooth turned off, or no Bluetooth on this PC.
            _searching = false;
            SetBusy(false, Strings.BtOff);
        }
        finally
        {
            _searching = false;
            if (!IsDisposed) UpdateButtons();
        }
    }

    /// <summary>Pairs if needed (Windows asks for approval), then checks the printer answers.</summary>
    private async Task ConnectAsync()
    {
        if (_list.SelectedItem is not BluetoothPrinterInfo printer) return;
        try
        {
            if (!printer.Paired)
            {
                SetBusy(true, Strings.BtPairing);
                if (await BluetoothPrinters.PairAsync(printer.Address, _closing.Token) is string problem)
                {
                    SetBusy(false, problem);
                    return;
                }
                printer = printer with { Paired = true };
            }

            SetBusy(true, Strings.BtTesting);
            var port = new PrinterPort(printer.Address);
            var state = await PrinterStatus.QueryAsync(port, _closing.Token);
            if (state.Power != PrinterPower.On)
            {
                // A first connection is sometimes dropped at once (e.g. while Windows is still searching
                // the air): one more try after a pause before giving up.
                await Task.Delay(800, _closing.Token);
                state = await PrinterStatus.QueryAsync(port, _closing.Token);
            }
            if (state.Power != PrinterPower.On)
            {
                SetBusy(false, state.Detail ?? Strings.BtNotReachable);
                return;
            }
            Chosen = printer;
            _busy = false;
            DialogResult = DialogResult.OK;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException)
        {
            SetBusy(false, ex.Message);
        }
    }

    private void SetBusy(bool busy, string message)
    {
        if (IsDisposed) return;
        _busy = busy;
        UseWaitCursor = busy;
        _status.Text = message;
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        _connect.Enabled = !_busy && _list.SelectedItem is BluetoothPrinterInfo;
        _search.Enabled = !_busy && !_searching;
        _list.Enabled = !_busy;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _closing.Dispose();
        base.Dispose(disposing);
    }
}
