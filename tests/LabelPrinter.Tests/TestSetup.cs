using System.Runtime.CompilerServices;

namespace LabelPrinter.Tests;

/// <summary>
/// Set once, before any test runs: an error in a window's message loop is thrown, so the test that caused it
/// fails, instead of WinForms showing its "unhandled exception" dialog on the screen of whoever runs the tests
/// (where it waits for a click while the run reports green).
/// </summary>
internal static class TestSetup
{
    [ModuleInitializer]
    internal static void Initialize() => Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
}
