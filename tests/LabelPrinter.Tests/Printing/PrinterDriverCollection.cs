namespace LabelPrinter.Tests;

/// <summary>
/// Tests that print to a file through the Windows printer driver. They run one at a time: two jobs
/// spooled to the same printer at once can make one of them wait past the test's timeout.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PrinterDriverCollection
{
    public const string Name = "Printer driver";
}
