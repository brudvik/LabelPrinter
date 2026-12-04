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
                // A step that fails is written down and skipped, so the run goes on instead of stopping at an error dialog.
                try
                {
                switch (parts[0])
                {
                    case var m when m.StartsWith("main"): SaveWindow(file); break;
                    case var m when m.StartsWith("status"): SaveStatusBar(file); break; // status, status2 … // main, main2 … (the window at that point)
                    case "wait": await Task.Delay(int.Parse(arg)); break;
                    case "list": SetDataFile(arg); SetDataPicks(null, _data is { } d0 ? ListPicks.GuessCopiesColumn(d0.Columns) : null); break;
                    case "rows": SetDataPicks(arg, _copiesColumn); break;
                    case "showcard": { _showInCards(_pictureCard!); break; } // showcard=picture
                    case "picture": SetPicture(Convert.ToBase64String(ImageDithering.ForLabel(arg))); break;
                    case "text": _text.Text = arg.Replace("\\n", Environment.NewLine); break;
                    case "copies": _copies.Value = int.Parse(arg); break;
                    case "preview": await CaptureDialog(file, () => { using var d = new PrintPreviewDialog(BuildRun()); d.ShowDialog(this); }); break;
                    case "reprint": await CaptureDialog(file, () => { using var d = new PrintPreviewDialog(BuildRun(), choose: true); d.ShowDialog(this); }); break;
                    case "bluetooth": await CaptureDialog(file, () => { using var d = new BluetoothDialog(); d.ShowDialog(this); }, 6000); break;
                    case "about": await CaptureDialog(file, ShowAbout); break;
                    case "crop": await CaptureDialog(file, () => { using var d = new CropDialog(_picture!); d.ShowDialog(this); }); break;
                    case "nobg": EditPicture(PictureEdits.RemoveBackground); break;
                    case "pdf": { var run = BuildRun(); LabelExport.SavePdf(arg, run.Total, run.Render, run.WidthMm, run.HeightMm); break; } // pdf=<path>
                    case "bright": _pictureBrightness.Value = int.Parse(arg); break;
                    case "pattern": _shapeFilled.Checked = true; _shapePattern.SelectedIndex = (int)Enum.Parse<FillPattern>(arg, true); break;
                    case "templatedir": _templates = new TemplateLibrary(arg); break; // keeps test templates out of the user's own
                    case "savetemplate": _templates.Save(arg, CurrentDocument()); break;
                    case "saveprompt": await CaptureDialog(file, SaveAsTemplate); break;
                    case "motifs": await CaptureDialog(file, () => { using var d = new MotifDialog(); d.ShowDialog(this); }); break;
                    case "motif": _pictureDither.Checked = false; SetPicture(Motifs.PictureData(arg)); break;
                    case var t when t.StartsWith("templates"): // templates, templates=<group index>, templates=?<search>
                        await CaptureDialog(file, () =>
                        {
                            using var d = new TemplateDialog(_templates, new SizeF((float)_widthMm.Value, (float)_heightMm.Value), _icons);
                            if (arg.Length > 0)
                                d.Shown += (_, _) => d.Preset(arg.StartsWith('?') ? 0 : int.Parse(arg), arg.StartsWith('?') ? arg[1..] : "");
                            d.ShowDialog(this);
                        }, 1500);
                        break;
                    case "expand": foreach (var card in new[] { _codeCard, _pictureCard }) card!.Expanded = true; break;
                    case "code": _codeType.SelectedIndex = 1; _codeData.Text = arg; break;
                    case "wifi": // wifi=name|password: the Wi-Fi form, filled in as a user would
                        _codeType.SelectedItem = _codeType.Items.Cast<CodeChoice>().First(c => c.Wifi);
                        _wifiName.Text = arg.Split('|')[0];
                        _wifiPassword.Text = arg.Split('|').ElementAtOrDefault(1) ?? "";
                        break;
                    case "dump":
                        File.WriteAllText(Path.ChangeExtension(file, ".txt"), Dump(arg == "preview" ? _split.Panel2 : _split.Panel1, 0)
                            + $"fit={FitScale} scale={PreviewScale} real={RealScale} zoom={_zoom} dots={_showDots.Checked} host={_previewHost.ClientSize} "
                            + $"canvas={_preview.Size} bar={_previewBar.Size} label={_label?.Size} dpi={DeviceDpi}");
                        break;
                    case "zoom": SetZoom(arg == "fit" ? null : float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture)); break;
                    case "dots": _showDots.Checked = arg != "off"; break;
                    case "grid": _snapGrid.Checked = arg != "off"; break;
                    case "select": SelectElement(KeyOf(CurrentDocument(), int.Parse(arg))); _preview.Focus(); break;
                    case "drag": SnapshotDrag(arg); break; // drag=<grip>:<dx mm>:<dy mm>: as a mouse would, still held
                    case "drop": EndDrag(); break;
                    case "insert": SnapshotInsert(arg); break; // insert=text|code|line|frame|ellipse|motif:<key>
                    case "delete": DeleteSelected(); break;
                    case "dup": DuplicateSelected(); break;
                    case "all": SelectAll(); break;
                    case "copy": CopySelected(); break;
                    case "lock": LockSelected(); break;
                    case "newtab": MakeRoomForLabel(); break; // another label tab (empty), shown
                    case "slot": SwitchToSlot(int.Parse(arg)); break;
                    case "placex": _placeX.Value = decimal.Parse(arg, System.Globalization.CultureInfo.InvariantCulture); break;
                    case "placew": _placeW.Value = decimal.Parse(arg, System.Globalization.CultureInfo.InvariantCulture); break;
                    case "placeangle": _placeAngle.Value = decimal.Parse(arg, System.Globalization.CultureInfo.InvariantCulture); break;
                    case "dash": _shapeDash.SelectedIndex = int.Parse(arg); break; // dash=<0..2> on the chosen shape
                    case "arrows": _shapeStartArrow.Checked = arg.Contains('s'); _shapeEndArrow.Checked = arg.Contains('e'); break;
                    case "rounded": _shapeRounded.Checked = true; break;
                    case "style": // style=<b,i,u letters>:<line spacing>:<letter spacing %>
                        { var p = arg.Split(':'); _bold.Checked = p[0].Contains('b'); _italic.Checked = p[0].Contains('i'); _underline.Checked = p[0].Contains('u'); _textOnBlack.Checked = p[0].Contains('w');
                          _lineSpacing.Value = decimal.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture); _letterSpacing.Value = decimal.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture); break; }
                    case "paste": Paste(); break;
                    case "tab": _ribbon?.Show(int.Parse(arg)); break; // tab=<n>: a ribbon tab, 0 = Home
                    case "keytips": _keyTips?.Show(int.Parse(arg)); break; // keytips=1: the tabs' letters, 2: the commands'
                    case "align": AlignSelected(Enum.Parse<AlignTo>(arg)); break;
                    case "spread": DistributeSelected(arg == "h"); break;
                    case "type": BeginTextInPlace(SelectedIndices(CurrentDocument()).LastOrDefault(-1)); break; // open the chosen text on the label
                    case "add": ToggleInSelection(CurrentDocument(), int.Parse(arg)); break; // add=<index>: as a Ctrl-click
                    case "group": GroupSelected(); break;
                    case "ungroup": UngroupSelected(); break;
                    case "fold": _foldedGroups.Add(int.Parse(arg)); UpdateLayers(); break;
                    case "state": // shows a made-up printer state, to see every colour without the printer in that state
                        _statusTimer.Stop();
                        ShowState(arg switch
                        {
                            "lid" => new PrinterState(PrinterPower.On, 80, PaperOk: false, CoverOpen: true),
                            "paper" => new PrinterState(PrinterPower.On, 60, PaperOk: false, CoverOpen: false),
                            "low" => new PrinterState(PrinterPower.On, 9, PaperOk: true, CoverOpen: false),
                            "off" => new PrinterState(PrinterPower.Off),
                            _ => new PrinterState(PrinterPower.Unknown),
                        });
                        break;
                    case "dwm": // what Windows reports about the frame (the title bar is not in DrawToBitmap's picture)
                        File.WriteAllText(Path.ChangeExtension(file, ".txt"),
                            $"dark={WindowStyling.DarkTitleBar(this)} captionSetResult=0x{WindowStyling.SetCaptionResult(this, Theme.Surface):X8} surface={Theme.Surface}");
                        break;
                    case "settings": await CaptureDropDown(_printerSettingsButton!, file); break;
                    case "models": await CaptureDropDown(_modelMenu!, file); break;
                    case "custom": _size.SelectedItem = CustomSizeChoice; break;
                    case "jobs": await CaptureDialog(file, ShowJobsForSnapshot); break;
                    case "autosettings": await CaptureDialog(file, () =>
                    {
                        using var d = new AutomationDialog(new AutomationSettings { InboxEnabled = true, InboxFolder = SnapshotInbox });
                        d.ShowDialog(this);
                    }); break;
                    case "listwin": await CaptureDialog(file, () => // the list window, row 2 unticked and a price changed
                    {
                        using var d = new ListDialog(_dataFile!, _dataRaw!, new DataEdits([new(0, _dataRaw!.Columns[^1], "59,90")]),
                            [.. Enumerable.Range(0, _dataRaw.Rows.Count).Where(r => r != 1)], CopiesColumn, () => null, (l, r, c) => BuildRun(l, r, c),
                            (l, r, c) => ListPicks.Plan(l.Rows, r, c, (int)_copies.Value).Count);
                        d.ShowDialog(this);
                    }); break;
                    case "fontlist": // the font list open, with its search box
                        if (_font.DropDown.OpenForSnapshot() is { } list) { await Task.Delay(600); Save(list, file); list.Close(); }
                        break;
                    case "savesize": _settings.LabelSizes.Add(new(arg, (float)_widthMm.Value, (float)_heightMm.Value)); ReloadSizes(arg); break;
                    case "menu": await CaptureDropDown((ToolStripDropDownItem)MainMenuStrip!.Items[int.Parse(arg)], file); break;
                    default: OnSnapshotStep(parts[0], arg, file); break;
                }
                }
                catch (Exception ex)
                {
                    File.AppendAllText(Path.Combine(dir, $"{prefix}-errors.txt"), $"{step}: {ex}{Environment.NewLine}");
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
        sb.AppendLine($"{new string(' ', depth * 2)}{c.GetType().Name} '{c.AccessibleName ?? c.Text}' {c.Bounds} visible={c.Visible} dock={c.Dock}"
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

    /// <summary>
    /// Draws the main window. DrawToBitmap paints overlapping children in the wrong order (the bar floating over
    /// the preview ends up under it), so the bar is drawn again on top, where it shows on screen.
    /// </summary>
    private void SaveWindow(string file)
    {
        using var bmp = new Bitmap(Width, Height);
        DrawToBitmap(bmp, new Rectangle(Point.Empty, Size));
        // Windows floating over this one (the key tips) are not in its picture: draw them on, see-through as on screen.
        foreach (var owned in OwnedForms.Where(f => f.Visible))
        {
            using var over = new Bitmap(owned.Width, owned.Height);
            owned.DrawToBitmap(over, new Rectangle(Point.Empty, over.Size));
            over.MakeTransparent(owned.TransparencyKey);
            using var g = Graphics.FromImage(bmp);
            g.DrawImage(over, owned.Left - Left, owned.Top - Top);
        }
        if (_previewBar.Visible)
        {
            using var bar = new Bitmap(_previewBar.Width, _previewBar.Height);
            _previewBar.DrawToBitmap(bar, new Rectangle(Point.Empty, bar.Size));
            var at = PointToClient(_previewBar.Parent!.PointToScreen(_previewBar.Location));
            var frame = PointToScreen(Point.Empty);
            using var g = Graphics.FromImage(bmp);
            g.DrawImage(bar, at.X + frame.X - Left, at.Y + frame.Y - Top);
        }
        bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
    }

    /// <summary>Draws the status bar alone, at twice the size, to check it closely.</summary>
    private void SaveStatusBar(string file)
    {
        var strip = Controls.OfType<StatusStrip>().First();
        using var bmp = new Bitmap(strip.Width, strip.Height);
        strip.DrawToBitmap(bmp, new Rectangle(Point.Empty, strip.Size));
        using var big = new Bitmap(Math.Min(bmp.Width, 700) * 2, bmp.Height * 2);
        using (var g = Graphics.FromImage(big))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            g.DrawImage(bmp, new Rectangle(0, 0, big.Width, big.Height), new Rectangle(0, 0, big.Width / 2, bmp.Height), GraphicsUnit.Pixel);
        }
        big.Save(file, System.Drawing.Imaging.ImageFormat.Png);
    }

    /// <summary>Draws a window (its client area, as the user sees it inside the frame) to a PNG file.</summary>
    private static void Save(Control control, string file)
    {
        using var bmp = new Bitmap(control.Width, control.Height);
        control.DrawToBitmap(bmp, new Rectangle(Point.Empty, control.Size));
        bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
    }

    /// <summary>Inserts an element as Insert's commands do (a motif by its key, without the dialog).</summary>
    private void SnapshotInsert(string arg)
    {
        switch (arg)
        {
            case "text": InsertText(); break;
            case "code": InsertCode(); break;
            case "line": InsertShape(ShapeKind.Line); break;
            case "frame": InsertShape(ShapeKind.Rectangle); break;
            case "ellipse": InsertShape(ShapeKind.Ellipse); break;
            case var k when Enum.TryParse<ShapeKind>(k, true, out var kind): InsertShape(kind); break; // insert=star
            case var m when m.StartsWith("motif:"): InsertPicture(Motifs.PictureData(m[6..])!, dither: false); break;
        }
        _preview.Focus();
    }

    /// <summary>Drags the chosen element's <paramref name="arg"/> grip (Body, SE …) by dx, dy mm, through the same steps as the mouse.</summary>
    private void SnapshotDrag(string arg)
    {
        var parts = arg.Split(':');
        var grip = Enum.Parse<Grip>(parts[0]);
        float dx = float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
        float dy = float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture);
        var doc = CurrentDocument();
        var chosen = SelectedIndices(doc);
        var box = ChosenFrame(doc, chosen, out float rotation);
        var from = grip switch
        {
            Grip.Body => ElementFrame.Centre(box),
            Grip.Rotate => TurnHandleAt(box, rotation),
            _ => ElementFrame.HandleAt(box, rotation, grip),
        };
        _drag = NewDrag(doc, grip, from, Point.Empty);
        _drag.Started = true;
        TakeOverLayout();
        DragTo(new PointF(from.X + dx, from.Y + dy), Keys.None);
        _preview.Invalidate();
    }
}
#endif
