namespace LabelPrinter.Tests;

/// <summary>Runs a test on a thread of its own that windows can live on (STA), as the app's UI thread is.</summary>
internal static class UiThread
{
    /// <summary>Runs <paramref name="test"/> there and passes on what it throws.</summary>
    public static void Run(Action test)
    {
        Exception? failed = null;
        var thread = new Thread(() => { try { test(); } catch (Exception ex) { failed = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failed is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failed).Throw();
    }
}
