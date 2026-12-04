#if DEBUG
namespace LabelPrinter;

/// <summary>
/// Debug builds only: lets the window draw itself and its dialogs to PNG files, for checking the look in light
/// and dark mode and with larger text without anyone at the screen (it works with the PC locked, where screen
/// captures and clicks do not). Not part of the released app.
/// <para>
/// Set <c>LABELPRINTER_SNAPSHOT_DIR</c> to a folder; <c>LABELPRINTER_SNAPSHOT_PREFIX</c> names the files;
/// <c>LABELPRINTER_SNAPSHOT_STEPS</c> is a comma-separated list of what to draw, in order:
/// <c>main</c> (the window), <c>preview</c> (print preview), <c>bluetooth</c> (the connect dialog),
/// <c>about</c>, <c>list=path</c> (open a CSV list first), <c>picture=path</c>, <c>text=...</c> (\n for new lines),
/// <c>copies=n</c>, <c>wait=ms</c>, <c>settings</c> (the printer settings panel), <c>menu=n</c> (the n-th menu). The app then closes without saving its settings.
/// </para>
/// </summary>
public sealed partial class MainForm
{
    partial void StartSnapshots()
    {
        string? dir = Environment.GetEnvironmentVariable("LABELPRINTER_SNAPSHOT_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        _snapshotRun = true;
        string prefix = Environment.GetEnvironmentVariable("LABELPRINTER_SNAPSHOT_PREFIX") ?? "snap";
        string[] steps = (Environment.GetEnvironmentVariable("LABELPRINTER_SNAPSHOT_STEPS") ?? "main").Split(',');
        Shown += async (_, _) =>
        {
            await Task.Delay(4000); // let the printer status arrive
            foreach (string step in steps)
            {
                string[] parts = step.Split('=', 2);
                string arg = parts.Length > 1 ? parts[1] : "";
                string file = Path.Combine(dir, parts[0] == "menu" ? $"{prefix}-menu{arg}.png" : $"{prefix}-{parts[0]}.png");
                switch (parts[0])
                {
                    case var m when m.StartsWith("main"): Save(this, file); break; // main, main2 … (the window at that point)
                    case "wait": await Task.Delay(int.Parse(arg)); break;
                    case "list": SetDataFile(arg); break;
                    case "picture": SetPicture(Convert.ToBase64String(ImageDithering.ForLabel(arg))); break;
                    case "text": _text.Text = arg.Replace("\\n", Environment.NewLine); break;
                    case "copies": _copies.Value = int.Parse(arg); break;
                    case "preview": await CaptureDialog(file, () => { using var d = new PrintPreviewDialog(BuildRun()); d.ShowDialog(this); }); break;
                    case "bluetooth": await CaptureDialog(file, () => { using var d = new BluetoothDialog(); d.ShowDialog(this); }, 6000); break;
                    case "about": await CaptureDialog(file, ShowAbout); break;
                    case "expand": foreach (var card in new[] { _codeCard, _pictureCard, _dataCard }) card!.Expanded = true; break;
                    case "code": _codeType.SelectedIndex = 1; _codeData.Text = arg; break;
                    case "dump": File.WriteAllText(Path.ChangeExtension(file, ".txt"), Dump(_split.Panel1, 0)); break;
                    case "settings": await CaptureDropDown(_printerSettingsButton!, file); break;
                    case "menu": await CaptureDropDown((ToolStripDropDownItem)MainMenuStrip!.Items[int.Parse(arg)], file); break;
                    default: OnSnapshotStep(parts[0], arg, file); break;
                }
                await Task.Delay(300);
            }
            Close();
        };
    }

    /// <summary>A hook for steps added with later work (e.g. opening a menu).</summary>
    partial void OnSnapshotStep(string step, string arg, string file);

    /// <summary>
    /// Runs <paramref name="open"/>, which shows a dialog modally; once the dialog has settled it is drawn to
    /// a file and closed, so <paramref name="open"/> returns.
    /// </summary>
    private async Task CaptureDialog(string file, Action open, int settleMs = 1200)
    {
        var timer = new System.Windows.Forms.Timer { Interval = settleMs };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var dialog = Application.OpenForms.Cast<Form>().LastOrDefault(f => f != this && f.Visible);
            if (dialog is null) return;
            Save(dialog, file);
            dialog.Close();
        };
        timer.Start();
        open();
        timer.Dispose();
        await Task.Yield();
    }

    /// <summary>The control tree under <paramref name="c"/> with bounds, for checking a layout.</summary>
    private static string Dump(Control c, int depth)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"{new string(' ', depth * 2)}{c.GetType().Name} {c.Bounds} visible={c.Visible} dock={c.Dock}"
            + (c is ScrollableControl sc ? $" display={sc.DisplayRectangle} minScroll={sc.AutoScrollMinSize}" : ""));
        if (depth < 4) foreach (Control child in c.Controls) sb.Append(Dump(child, depth + 1));
        return sb.ToString();
    }

    /// <summary>Opens a menu or drop-down panel, draws it to a file and closes it.</summary>
    private static async Task CaptureDropDown(ToolStripDropDownItem item, string file)
    {
        item.ShowDropDown();
        await Task.Delay(600);
        Save(item.DropDown, file);
        item.HideDropDown();
    }

    /// <summary>Draws a window (its client area, as the user sees it inside the frame) to a PNG file.</summary>
    private static void Save(Control control, string file)
    {
        using var bmp = new Bitmap(control.Width, control.Height);
        control.DrawToBitmap(bmp, new Rectangle(Point.Empty, control.Size));
        bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
    }
}
#endif
