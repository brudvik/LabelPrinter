namespace LabelPrinter.Tests;

/// <summary>
/// The watched folder, in a temporary folder and with a stand-in printer (nothing reaches a real one): a file
/// in a template's folder prints one label per row and moves to Done; a file that cannot print moves to
/// Failed with a note saying why; files left there before it started are taken; the template folders are made.
/// </summary>
public sealed class InboxWatcherTests : IDisposable
{
    private readonly string _templates = Directory.CreateTempSubdirectory("inbox-templates").FullName;
    private readonly string _inbox = Directory.CreateTempSubdirectory("inbox").FullName;
    private readonly AutomationSettings _settings = new();
    private readonly JobQueue _queue;
    private readonly List<int> _printed = [];

    public InboxWatcherTests()
    {
        var library = new TemplateLibrary(_templates);
        library.Save("Jam", new LabelDocument().WithMain(new TextElement { Text = "{Product}" }, null, null));
        _queue = new JobQueue(() => _settings, library);
        _queue.SetPrinter(run =>
        {
            lock (_printed) _printed.Add(run.Total);
            return Task.FromResult<string?>(null);
        });
    }

    public void Dispose()
    {
        _queue.Dispose();
        Directory.Delete(_templates, recursive: true);
        Directory.Delete(_inbox, recursive: true);
    }

    private InboxWatcher Watch() => new(_inbox, _queue, ["Jam"]);

    /// <summary>Waits (ten seconds at most) for a file to turn up in <paramref name="folder"/>; returns them.</summary>
    private static string[] WaitForFiles(string folder, int count = 1)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < until)
        {
            if (Directory.Exists(folder) && Directory.GetFiles(folder) is { } files && files.Length >= count) return files;
            Thread.Sleep(50);
        }
        return Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
    }

    [Fact]
    public void Makes_a_folder_for_each_template()
    {
        using var watcher = Watch();
        Assert.True(Directory.Exists(Path.Combine(_inbox, "Jam")));
    }

    [Fact]
    public void A_file_in_a_template_folder_prints_a_label_per_row_and_moves_to_done()
    {
        using var watcher = Watch();
        File.WriteAllText(Path.Combine(_inbox, "Jam", "today.csv"), "Product\nBlueberry\nRaspberry\nStrawberry\n");
        var done = WaitForFiles(Path.Combine(_inbox, "Jam", InboxWatcher.DoneFolder));
        Assert.Single(done);
        Assert.EndsWith("today.csv", done[0]);
        Assert.False(File.Exists(Path.Combine(_inbox, "Jam", "today.csv")));
        Assert.Equal([3], _printed);
        var job = Assert.Single(_queue.Jobs);
        Assert.Equal(JobSource.Folder, job.Request.Source);
        Assert.Equal("today.csv", job.Request.From);
    }

    [Fact]
    public void A_file_that_cannot_print_moves_to_failed_with_a_note_saying_why()
    {
        using var watcher = Watch();
        File.WriteAllText(Path.Combine(_inbox, "Jam", "wrong.csv"), "Name\nBlueberry\n"); // no Product column
        var failed = WaitForFiles(Path.Combine(_inbox, "Jam", InboxWatcher.FailedFolder), 2);
        Assert.Equal(2, failed.Length);
        string note = File.ReadAllText(Assert.Single(failed, f => f.EndsWith(".txt")));
        Assert.Contains("Product", note);
        Assert.Empty(_printed);
    }

    [Fact]
    public void A_file_for_no_template_or_straight_in_the_inbox_fails()
    {
        using var watcher = Watch();
        File.WriteAllText(Path.Combine(_inbox, "loose.csv"), "Product\nBlueberry\n");
        Directory.CreateDirectory(Path.Combine(_inbox, "Nothing"));
        File.WriteAllText(Path.Combine(_inbox, "Nothing", "lost.csv"), "Product\nBlueberry\n");
        Assert.Equal(2, WaitForFiles(Path.Combine(_inbox, InboxWatcher.FailedFolder), 2).Length);
        Assert.Equal(2, WaitForFiles(Path.Combine(_inbox, "Nothing", InboxWatcher.FailedFolder), 2).Length);
        Assert.Empty(_printed);
    }

    [Fact]
    public void Files_left_before_it_started_are_taken_and_other_files_are_left_alone()
    {
        Directory.CreateDirectory(Path.Combine(_inbox, "Jam"));
        File.WriteAllText(Path.Combine(_inbox, "Jam", "waiting.csv"), "Product\nBlueberry\n");
        File.WriteAllText(Path.Combine(_inbox, "Jam", "readme.md"), "not a list");
        using var watcher = Watch();
        Assert.Single(WaitForFiles(Path.Combine(_inbox, "Jam", InboxWatcher.DoneFolder)));
        Assert.True(File.Exists(Path.Combine(_inbox, "Jam", "readme.md")));
        Assert.Equal([1], _printed);
    }
}
