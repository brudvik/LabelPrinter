namespace LabelPrinter;

/// <summary>
/// Exporting labels for other programs (File menu): the label shown as a PNG picture, or every label the
/// print job would make (each list row and copy, counters numbered) as a PDF with a page per label.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>The File menu's two export items.</summary>
    private ToolStripItem[] ExportItems() =>
    [
        new ToolStripMenuItem(Strings.MenuExportPng, _icons.Glyph(Icons.Image), (_, _) => ExportPng()),
        new ToolStripMenuItem(Strings.MenuExportPdf, _icons.Glyph(Icons.DocumentTable), async (_, _) => await ExportPdf()),
    ];

    /// <summary>Asks where to save, with the label's name and the given kind of file suggested.</summary>
    private string? AskExportPath(string filter, string extension)
    {
        using var dlg = new SaveFileDialog
        {
            Filter = filter,
            DefaultExt = extension,
            FileName = Path.GetFileNameWithoutExtension(_currentFile) ?? Path.GetFileNameWithoutExtension(SafeFileName(ShownTitle)),
            InitialDirectory = _currentFile is not null ? Path.GetDirectoryName(_currentFile) : SuggestedFolder(),
        };
        return dlg.ShowDialog(this) == DialogResult.OK ? dlg.FileName : null;
    }

    /// <summary>A title made safe to use as a file name.</summary>
    private static string SafeFileName(string title) =>
        string.Concat(title.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim() is { Length: > 0 } name ? name : "label";

    /// <summary>The label as shown (with the list row shown in the preview) as a PNG of the printer's dots.</summary>
    private void ExportPng()
    {
        if (AskExportPath(Strings.ExportPngFilter, "png") is not string path) return;
        try
        {
            using var label = LabelRenderer.Render(CurrentScene(out _), out _);
            LabelExport.SavePng(label, path);
            _messageLabel.Text = string.Format(Strings.Exported, Path.GetFileName(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException)
        {
            MessageDialog.Error(this, ex.Message, Strings.ExportFailed);
        }
    }

    /// <summary>
    /// Every label the print job would make, a page each, as a PDF. A long list can be thousands of labels:
    /// they are drawn off the window's thread, as when printing, with the print commands held meanwhile.
    /// </summary>
    private async Task ExportPdf()
    {
        if (_printing) return;
        // As when printing: the list is read again, so its current rows are exported.
        if (_dataFile is not null)
        {
            bool read = ReloadData(showErrors: true);
            UpdateDataSection();
            UpdatePreview();
            if (!read) return;
        }
        var run = BuildRun();
        if (run.Total == 0)
        {
            MessageDialog.Warning(this, Strings.DataNothingToPrint, Strings.DataHeader);
            return;
        }
        if (AskExportPath(Strings.ExportPdfFilter, "pdf") is not string path) return;
        await RunPrintJob(async () =>
        {
            ShowBusy(string.Format(Strings.ExportingPages, run.Total));
            UseWaitCursor = true;
            try
            {
                await Task.Run(() => LabelExport.SavePdf(path, run.Total, run.Render, run.WidthMm, run.HeightMm));
                _messageLabel.Text = string.Format(Strings.ExportedPages, Path.GetFileName(path), run.Total); // stays: not the busy text
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OutOfMemoryException
                or System.Runtime.InteropServices.ExternalException)
            {
                // A file cut off part way is no PDF: it is not left behind.
                try { File.Delete(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                MessageDialog.Error(this, ex.Message, Strings.ExportFailed);
            }
            finally { UseWaitCursor = false; }
        });
    }
}
