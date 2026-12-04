#if DEBUG
namespace LabelPrinter;

/// <summary>
/// The part of the main window's debug snapshots that shows the job list: a host of its own (not the app's,
/// so nothing is started and Windows is left alone), the current label saved as a template in the snapshot
/// run's own settings folder, and three jobs for it (one in line, one turned away, one waiting for a click).
/// Nothing prints: the host has no printer.
/// </summary>
public sealed partial class MainForm
{
    private void ShowJobsForSnapshot()
    {
        var settings = new AutomationSettings { InboxEnabled = true, HttpEnabled = true };
        using var host = AutomationHost.Detached(settings);
        var columns = CurrentDocument().MissingFields([]);
        new TemplateLibrary().Save("Snapshot", CurrentDocument());
        var row = columns.ToDictionary(c => c, c => "1");
        host.Queue.Submit(new JobRequest("Snapshot", [row, row], 1, JobSource.Folder, "priser.csv"));
        host.Queue.Submit(new JobRequest("Finnes ikke", null, 1, JobSource.Http, "127.0.0.1"));
        settings.ConfirmEachJob = true;
        host.Queue.Submit(new JobRequest("Snapshot", [row], 3, JobSource.CommandLine, "LabelPrinter.exe print"));
        using var dialog = new JobsDialog(host, () => { });
        dialog.ShowDialog(this);
    }
}
#endif
