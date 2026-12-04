namespace LabelPrinter;

/// <summary>
/// Printing: checking the printer is ready, the print preview, sending every label of a job (directly or
/// through a Windows driver), calibration, and keeping the window busy-but-usable while a job runs.
/// </summary>
public sealed partial class MainForm
{
    // While a print job runs: the commands that start one are disabled and a moving bar shows it is busy.
    // Over Bluetooth a job takes a few seconds, and a second press would print everything twice.
    private bool _printing;

    private string? _busyMessage;   // the progress text shown, cleared at the end unless a result replaced it
    private readonly List<ToolStripItem> _printCommands = [];
    private readonly ToolStripProgressBar _printProgress = new() { Style = ProgressBarStyle.Marquee, Visible = false, MarqueeAnimationSpeed = 30 };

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
        foreach (var b in _printButtons) b.Text = printing ? Strings.Printing : Strings.Print;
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
    private PrintRun BuildRun() => BuildRun(_data, _data is null ? null : PickedRows(), CopiesColumn);

    /// <summary>
    /// As above, from <paramref name="list"/> (the list window's, before it is taken), its <paramref name="rows"/>
    /// and the column the copies come from.
    /// </summary>
    private PrintRun BuildRun(LabelData? list, IReadOnlyList<int>? rows, string? copiesColumn)
    {
        int copies = (int)_copies.Value;
        var now = DateTime.Now;
        int first = (int)_counterStart.Value;
        var document = CurrentDocument();
        // From a list: the chosen rows, each as many times as its copies (the field, or its copies column).
        List<int>? plan = list is not null ? ListPicks.Plan(list.Rows, rows ?? [], ColumnOf(list, copiesColumn), copies) : null;
        int total = plan?.Count ?? copies;
        IReadOnlyList<LabelScene> scenes = plan is not null || UsesCounter
            ? Enumerable.Range(0, total).Select(i => document.ToScene(now, first + i, plan is null ? null! : list!.Rows[plan[i]], out _)).ToList()
            : [CurrentScene(out _)]; // every copy the same: one label repeated
        return new PrintRun((float)_widthMm.Value, (float)_heightMm.Value, scenes, total, plan, first, UsesCounter);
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
        if (total == 0)
        {
            // Chosen rows that cannot be read, or a copies column of noughts: nothing would print.
            MessageDialog.Warning(this, Strings.DataNothingToPrint, Strings.DataHeader);
            return;
        }

        // A code that cannot be drawn would silently be left out: say so first (the first row it happens in).
        string? problem = _codeProblemText;
        if (_data is not null)
        {
            problem = null;
            // Each row once: the first label made from it.
            var checkedRows = new HashSet<int>();
            for (int i = 0; i < run.Total && problem is null; i++)
            {
                if (!checkedRows.Add(run.ListRows![i])) continue;
                foreach (var code in run.SceneAt(i).Items.OfType<SceneCode>())
                    if (problem is null && BarcodeEncoder.Encode(code.CodeType, code.Data).Error is string error)
                        problem = string.Format(Strings.DataRowProblem, run.ListRows[i] + 1, error);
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
        _lastRun = run; // to print again if some come out wrong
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
        try
        {
            await Send(count, labelAt, widthMm, heightMm, offsetMm);
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            MessageDialog.Error(this, ex.Message, Strings.PrintFailed);
            return false;
        }
    }

    /// <summary>As <see cref="SendToPrinter"/>, but a failure is thrown, not shown (for jobs from other programs).</summary>
    private async Task Send(int count, Func<int, Bitmap> labelAt, float widthMm, float heightMm, float offsetMm)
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
                    var model = CurrentModel;
                    await Task.Run(() => DirectPrinter.PrintAsync(count, labelAt, widthMm, heightMm, offsetMm, density: density, port: port, model: model));
                }
                finally
                {
                    _usb.Release();
                    _quietUntil = DateTime.MinValue; // no pause needed after a direct print
                }
            }
            else if (_printer.SelectedItem is string printer)
            {
                var model = CurrentModel;
                await Task.Run(() => LabelPrintService.Print(printer, count, labelAt, widthMm, heightMm, offsetMm, model: model));
            }
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    /// <summary>Prints a millimetre ruler, then asks where the label's edges fell on it.</summary>
    private async Task DoCalibrate()
    {
        float height = (float)_heightMm.Value, head = CurrentModel.HeadWidthMm;
        if (!await SendToPrinter(1, _ => LabelRenderer.RenderCalibration(head, height), head, height, 0))
            return;

        using var dlg = new CalibrationDialog((float)_widthMm.Value, CurrentModel);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _offsetX.Value = Math.Clamp(dlg.OffsetMm, _offsetX.Minimum, _offsetX.Maximum); // also saves
            _messageLabel.Text = string.Format(Strings.OffsetSaved, _offsetX.Value.ToString("+0.0;-0.0;0"));
        }
    }
}
