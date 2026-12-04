namespace LabelPrinter;

/// <summary>
/// The job list: jobs from other programs, printed one at a time in the order they came. A job is checked as
/// it comes (its template found and filled, its labels counted against the ceiling), and built again just
/// before printing, so dates are the moment it prints and a template's counter carries on from the job
/// before. It prints through whatever printer the main window lends it (<see cref="SetPrinter"/>); while it
/// has none, or is paused, jobs wait. Safe to use from any thread; <see cref="Changed"/> may come on any.
/// </summary>
public sealed class JobQueue : IDisposable
{
    /// <summary>How many finished jobs are kept to look back on.</summary>
    public const int History = 200;

    private readonly Lock _lock = new();
    private readonly List<PrintJob> _jobs = [];
    private readonly Func<AutomationSettings> _settings;
    private readonly TemplateLibrary _library;
    private readonly SemaphoreSlim _wake = new(0);
    private readonly CancellationTokenSource _stop = new();
    private Func<PrintRun, Task<string?>>? _printer;
    private bool _paused;

    /// <param name="settings">The settings as they are now (the ceiling, whether jobs wait for a click).</param>
    /// <param name="library">Where templates are found by name.</param>
    public JobQueue(Func<AutomationSettings> settings, TemplateLibrary library)
    {
        _settings = settings;
        _library = library;
        _ = Task.Run(Run);
    }

    /// <summary>Something in the list changed: a job came, moved on, or the queue was paused.</summary>
    public event Action? Changed;

    /// <summary>The jobs, newest first.</summary>
    public IReadOnlyList<PrintJob> Jobs
    {
        get { lock (_lock) return [.. _jobs.AsEnumerable().Reverse()]; }
    }

    /// <summary>How many jobs are still to print (in line or waiting for a click).</summary>
    public int Waiting
    {
        get { lock (_lock) return _jobs.Count(j => j.Status is JobStatus.Queued or JobStatus.NeedsApproval); }
    }

    /// <summary>Whether there is a printer to print through now (the window is open, or hidden beside the clock).</summary>
    public bool HasPrinter => _printer is not null;

    /// <summary>While paused, jobs come in and wait; none is printed.</summary>
    public bool Paused
    {
        get => _paused;
        set { _paused = value; Notify(); }
    }

    /// <summary>
    /// Sets what prints a job's labels: returns null when they were sent, or why not. It is called on the
    /// queue's own thread and must get to the window's thread itself. Null: no printer now, jobs wait.
    /// </summary>
    public void SetPrinter(Func<PrintRun, Task<string?>>? printer)
    {
        _printer = printer;
        _wake.Release();
    }

    /// <summary>Takes a job in: checks it, and puts it in line (or turns it away, saying why).</summary>
    public PrintJob Submit(JobRequest request)
    {
        var job = new PrintJob(request, DateTime.Now);
        var settings = _settings();
        JobBuilder.Result built;
        try { built = JobBuilder.Build(request, _library, job.Received); }
        catch (Exception ex) { built = new(null, null, ex.Message); } // a request that cannot be read: turned away, not thrown
        job.TemplateFile = built.TemplateFile;
        if (built.Problem is { } problem) (job.Status, job.Message) = (JobStatus.Failed, problem);
        else
        {
            job.Labels = built.Run!.Total;
            if (job.Labels > settings.MaxLabelsPerJob)
                (job.Status, job.Message) = (JobStatus.Failed, string.Format(Strings.JobTooMany, job.Labels, settings.MaxLabelsPerJob));
            else job.Status = settings.ConfirmEachJob ? JobStatus.NeedsApproval : JobStatus.Queued;
        }
        lock (_lock)
        {
            _jobs.Add(job);
            // Keep the list from growing for ever: the oldest finished jobs go.
            while (_jobs.Count > History && _jobs.FindIndex(j => !j.Open) is int old and >= 0) _jobs.RemoveAt(old);
        }
        Notify();
        return job;
    }

    /// <summary>Lets a job that waits for a click print.</summary>
    public void Approve(PrintJob job) => Move(job, JobStatus.NeedsApproval, JobStatus.Queued, null);

    /// <summary>Takes a job out of line (one being printed carries on).</summary>
    public void Cancel(PrintJob job)
    {
        Move(job, JobStatus.NeedsApproval, JobStatus.Cancelled, Strings.JobCancelled);
        Move(job, JobStatus.Queued, JobStatus.Cancelled, Strings.JobCancelled);
    }

    /// <summary>The same request again, as a new job (dates and counter as they are now).</summary>
    public PrintJob Retry(PrintJob job) => Submit(job.Request);

    /// <summary>The job with this number, if it is still in the list.</summary>
    public PrintJob? Find(int id)
    {
        lock (_lock) return _jobs.FirstOrDefault(j => j.Id == id);
    }

    private void Move(PrintJob job, JobStatus from, JobStatus to, string? message)
    {
        lock (_lock)
        {
            if (job.Status != from) return;
            job.Status = to;
            job.Message = message;
        }
        Notify();
    }

    private void Notify()
    {
        Changed?.Invoke();
        _wake.Release();
    }

    /// <summary>Prints jobs in line one by one, while there is a printer and the queue is not paused.</summary>
    private async Task Run()
    {
        while (!_stop.IsCancellationRequested)
        {
            try { await _wake.WaitAsync(_stop.Token); }
            catch (OperationCanceledException) { return; }
            while (!_paused && _printer is { } printer && Next() is { } job)
                await Print(job, printer);
        }
    }

    private PrintJob? Next()
    {
        lock (_lock)
        {
            var job = _jobs.FirstOrDefault(j => j.Status == JobStatus.Queued);
            if (job is not null) job.Status = JobStatus.Printing;
            return job;
        }
    }

    private async Task Print(PrintJob job, Func<PrintRun, Task<string?>> printer)
    {
        Changed?.Invoke();
        string? problem;
        // Built again now: today's date, and the counter where the job before left it.
        JobBuilder.Result built;
        try { built = JobBuilder.Build(job.Request, _library, DateTime.Now); }
        catch (Exception ex) { built = new(null, null, ex.Message); }
        if (built.Problem is not null) problem = built.Problem;
        else
        {
            job.Labels = built.Run!.Total;
            try { problem = await printer(built.Run); }
            catch (Exception ex) { problem = ex.Message; } // the queue must outlive a failed job
        }
        if (problem is null && built.Run!.UsesCounter && built.TemplateFile is { } file) JobBuilder.MoveCounterOn(file, job.Labels);
        lock (_lock)
        {
            job.Status = problem is null ? JobStatus.Done : JobStatus.Failed;
            job.Message = problem;
        }
        Changed?.Invoke();
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }
}
