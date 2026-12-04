namespace LabelPrinter;

/// <summary>
/// The part of the main window that prints the last job again: the labels exactly as they were sent (the
/// same counter numbers, list rows and dates), all of them or only those picked in the preview, for when
/// some came out wrong (the roll ran out, a label was creased). The counter does not move on: these are
/// numbers already given out.
/// </summary>
public sealed partial class MainForm
{
    private PrintRun? _lastRun; // the last job sent to the printer, kept to print again

    /// <summary>Shows the last job's labels to pick from, and prints the ones picked.</summary>
    private async Task ReprintClicked()
    {
        if (_printing) return;
        if (_lastRun is not { } run)
        {
            MessageDialog.Info(this, Strings.ReprintNothing, Strings.ReprintTitle);
            return;
        }
        IReadOnlyList<int> chosen;
        using (var dlg = new PrintPreviewDialog(run, choose: true))
        {
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            chosen = dlg.Chosen;
        }
        if (chosen.Count == 0) return;
        await RunPrintJob(async () =>
        {
            if (!await ReadyToPrint()) return;
            if (!await SendToPrinter(chosen.Count, i => run.Render(chosen[i]), run.WidthMm, run.HeightMm, (float)_offsetX.Value))
                return;
            _messageLabel.Text = string.Format(Strings.ReprintSent, chosen.Count, DateTime.Now.ToString("HH:mm"));
        });
    }
}
