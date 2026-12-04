namespace LabelPrinter.Tests;

/// <summary>
/// The job list, with a stand-in printer (nothing is ever sent to a real one): jobs print in order, wait while
/// paused, without a printer or for a click, are turned away over the ceiling, and a failure is kept.
/// </summary>
public sealed class JobQueueTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("queue").FullName;
    private readonly AutomationSettings _settings = new();
    private readonly JobQueue _queue;
    private readonly List<int> _printed = [];

    public JobQueueTests()
    {
        var library = new TemplateLibrary(_folder);
        library.Save("Enkel", new LabelDocument().WithMain(new TextElement { Text = "Hei" }, null, null));
        _queue = new JobQueue(() => _settings, library);
    }

    public void Dispose()
    {
        _queue.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private static JobRequest Request(int copies = 1) => new("Enkel", null, copies, JobSource.CommandLine, "test");

    private Task<string?> Printer(PrintRun run)
    {
        lock (_printed) _printed.Add(run.Total);
        return Task.FromResult<string?>(null);
    }

    /// <summary>Waits (a few seconds at most) for the queue's own thread to get <paramref name="job"/> to <paramref name="status"/>.</summary>
    private static void WaitFor(PrintJob job, JobStatus status)
    {
        var until = DateTime.UtcNow.AddSeconds(5);
        while (job.Status != status && DateTime.UtcNow < until) Thread.Sleep(20);
        Assert.Equal(status, job.Status);
    }

    [Fact]
    public void Jobs_wait_without_a_printer_and_print_in_order_once_there_is_one()
    {
        var first = _queue.Submit(Request(2));
        var second = _queue.Submit(Request(3));
        Thread.Sleep(100);
        Assert.Equal(JobStatus.Queued, first.Status);
        _queue.SetPrinter(Printer);
        WaitFor(second, JobStatus.Done);
        Assert.Equal(JobStatus.Done, first.Status);
        Assert.Equal([2, 3], _printed);
    }

    [Fact]
    public void A_paused_queue_or_a_job_waiting_for_a_click_does_not_print()
    {
        _queue.SetPrinter(Printer);
        _queue.Paused = true;
        var job = _queue.Submit(Request());
        Thread.Sleep(100);
        Assert.Equal(JobStatus.Queued, job.Status);
        _queue.Paused = false;
        WaitFor(job, JobStatus.Done);

        _settings.ConfirmEachJob = true;
        var asked = _queue.Submit(Request());
        Thread.Sleep(100);
        Assert.Equal(JobStatus.NeedsApproval, asked.Status);
        _queue.Approve(asked);
        WaitFor(asked, JobStatus.Done);
    }

    [Fact]
    public void Too_many_labels_or_a_printer_failure_fails_the_job_saying_why()
    {
        _settings.MaxLabelsPerJob = 5;
        var big = _queue.Submit(Request(6));
        Assert.Equal(JobStatus.Failed, big.Status);
        Assert.Contains("5", big.Message);

        _queue.SetPrinter(_ => Task.FromResult<string?>("Lokket er åpent"));
        var job = _queue.Submit(Request());
        WaitFor(job, JobStatus.Failed);
        Assert.Equal("Lokket er åpent", job.Message);
    }

    [Fact]
    public void A_cancelled_job_is_not_printed()
    {
        var job = _queue.Submit(Request());
        _queue.Cancel(job);
        _queue.SetPrinter(Printer);
        Thread.Sleep(150);
        Assert.Equal(JobStatus.Cancelled, job.Status);
        Assert.Empty(_printed);
    }
}
