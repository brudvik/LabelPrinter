#if DEBUG
namespace LabelPrinter;

/// <summary>
/// The part of the main window's debug snapshots that shows the job list as it looks in use: a host of its
/// own (not the app's, so nothing is started and Windows is left alone), the current label saved as a
/// template in the snapshot run's own settings folder, and jobs that went every way (printed, turned away,
/// waiting for a click, in line). The "printer" is a stand-in that only says yes: nothing is ever sent.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>
    /// The inbox folder the pictures show: a made-up one (never created), not the default under the user's
    /// Documents, whose path would put the account's name into published screenshots.
    /// </summary>
    private const string SnapshotInbox = @"D:\Labels\Inbox";

    private void ShowJobsForSnapshot()
    {
        var settings = new AutomationSettings { InboxEnabled = true, HttpEnabled = true, InboxFolder = SnapshotInbox };
        using var host = AutomationHost.Detached(settings);
        string name = CurrentDocument().DataFile is null ? "Snapshot" : Path.GetFileNameWithoutExtension(_currentFile ?? "Product label");
        new TemplateLibrary().Save(name, CurrentDocument());
        var fields = CurrentDocument().MissingFields([]);
        IReadOnlyList<IReadOnlyDictionary<string, string>> Rows(int from, int count) => _dataRaw is { } list
            ? [.. list.Rows.Skip(from).Take(count)]
            : [.. Enumerable.Range(0, count).Select(_ => (IReadOnlyDictionary<string, string>)fields.ToDictionary(f => f, f => "1"))];

        host.Queue.SetPrinter(_ => Task.FromResult<string?>(null)); // a stand-in: says "sent", sends nothing
        var printed = new[]
        {
            host.Queue.Submit(new JobRequest(name, Rows(0, 3), 2, JobSource.Folder, "orders-week-49.csv")),
            host.Queue.Submit(new JobRequest(name, Rows(3, 2), 1, JobSource.Http, "webshop (127.0.0.1)")),
            host.Queue.Submit(new JobRequest(name, Rows(5, 1), 4, JobSource.CommandLine, "LabelPrinter.exe print")),
        };
        var until = DateTime.UtcNow.AddSeconds(5);
        while (printed.Any(j => j.Open) && DateTime.UtcNow < until) Thread.Sleep(50);
        host.Queue.Submit(new JobRequest("Shelf label 2025", null, 1, JobSource.Http, "inventory-sync (127.0.0.1)"));
        host.Queue.Paused = true;
        host.Queue.Submit(new JobRequest(name, Rows(6, 2), 1, JobSource.Folder, "restock.xlsx"));
        settings.ConfirmEachJob = true;
        host.Queue.Submit(new JobRequest(name, Rows(0, 8), 1, JobSource.Http, "webshop (127.0.0.1)"));
        using var dialog = new JobsDialog(host, () => { });
        dialog.ShowDialog(this);
    }
}
#endif
