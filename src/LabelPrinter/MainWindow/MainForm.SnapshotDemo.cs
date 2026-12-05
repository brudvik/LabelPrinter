#if DEBUG
namespace LabelPrinter;

/// <summary>
/// The part of the main window's debug snapshots that makes the documentation's pictures: steps that write
/// the demo set (<c>makedemo=folder</c>), open a label in a tab (<c>open=path</c>), draw the app's logo
/// (<c>logo=path.png</c>), show the list window with the open list as it is (<c>demolist</c>), and the Updates
/// menu (<c>updates</c>) and its answer when looking in a copy that is not installed (<c>updatecheck</c>).
/// </summary>
public sealed partial class MainForm
{
    partial void OnSnapshotStep(string step, string arg, string file)
    {
        switch (step)
        {
            case "makedemo": DemoLabels.Write(arg); break;
            case "updates": _ = CaptureDropDown(_updatesMenu!, file); break; // the Updates menu (show its tab first)
            case "updatecheck": _ = CaptureDialog(file, () => _ = CheckForUpdatesAsked()); break; // "not installed" in a debug build
            case "open": OpenFile(Path.GetFullPath(arg)); break;
            case "logo":
                using (var icon = Icon.ExtractIcon(Application.ExecutablePath, 0, 256)!)
                using (var bitmap = icon.ToBitmap())
                    bitmap.Save(arg, System.Drawing.Imaging.ImageFormat.Png);
                break;
            case "demolist": // the list window with the open list: every row but one chosen, copies from its column
                _ = CaptureDialog(file, () =>
                {
                    using var d = new ListDialog(_dataFile!, _dataRaw!, null, [.. Enumerable.Range(0, _dataRaw!.Rows.Count).Where(r => r != 3)],
                        CopiesColumn, () => null, (l, r, c) => BuildRun(l, r, c), (l, r, c) => ListPicks.Plan(l.Rows, r, c, (int)_copies.Value).Count);
                    d.ShowDialog(this);
                });
                break;
            default: throw new ArgumentException($"Unknown snapshot step '{step}'.");
        }
    }
}
#endif
