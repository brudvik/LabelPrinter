namespace LabelPrinter;

/// <summary>
/// The list window's files: a new list, opening another, and saving as a CSV file (see <see cref="CsvWriter"/>).
/// An Excel workbook is only ever read: saving one makes a CSV file beside it, so the workbook is never
/// rewritten by the app. Saving writes the table as it is, typed changes included, which then stop being
/// changes laid over the file.
/// </summary>
public sealed partial class ListDialog
{
    private static bool IsExcel(string path) => Path.GetExtension(path).ToLowerInvariant() is ".xlsx" or ".xlsm";

    /// <summary>Starts a new, empty list, after asking about unsaved changes.</summary>
    private void NewList()
    {
        if (!MayLeave()) return;
        _search.Text = "";
        FillNew();
    }

    /// <summary>Opens another list in the table: every row ticked, no changes.</summary>
    private void OpenOther()
    {
        if (!MayLeave() || _pickFile() is not string path) return;
        try
        {
            var data = LabelData.Load(path);
            _search.Text = "";
            _copiesColumn = ListPicks.GuessCopiesColumn(data.Columns); // as when a list is opened in the main window
            Fill(path, data, null, [.. Enumerable.Range(0, data.Rows.Count)]);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageDialog.Error(this, ex.Message, Strings.DataOpenFailed);
        }
    }

    /// <summary>Whether the table may be replaced: nothing changed here, or the user lets it go.</summary>
    private bool MayLeave() =>
        !ChangedHere || MessageDialog.Confirm(this, Strings.ListDiscardText, Strings.ListTitle, Strings.ListDiscard, Strings.Cancel, DialogKind.Warning);

    /// <summary>
    /// Saves the table as a CSV file: to the list's own file, or (a new list, an Excel workbook, or
    /// <paramref name="saveAs"/>) to one the user names. Returns false if it was not saved.
    /// </summary>
    private bool Save(bool saveAs)
    {
        _grid.EndEdit();
        string? path = File;
        if (saveAs || path is null || IsExcel(path))
        {
            using var dlg = new SaveFileDialog
            {
                Filter = Strings.ListCsvFilter, DefaultExt = "csv", AddExtension = true, OverwritePrompt = true,
                FileName = path is null ? Strings.ListUntitled : Path.GetFileNameWithoutExtension(path) + ".csv",
                InitialDirectory = path is not null && Path.GetDirectoryName(path) is { } dir && Directory.Exists(dir)
                    ? dir : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return false;
            path = dlg.FileName;
        }
        try
        {
            // Empty rows are left out: the file would drop them when read anyway.
            var (_, ticked, rows) = Table();
            CsvWriter.Save(path, Columns, rows);
            var saved = LabelData.Load(path);
            string search = _search.Text;
            Fill(path, saved, null, ticked); // the saved file is now the list: no changes left to lay over it
            Saved = true;
            _search.Text = search;
            ApplySearch();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            MessageDialog.Error(this, ex.Message, Strings.ListSaveFailed);
            return false;
        }
    }

    /// <summary>
    /// Before a list whose shape changed (or that was never saved) is used: it is printed from its file, so
    /// it is saved first, if the user agrees. Returns false to stay in the window.
    /// </summary>
    private bool SaveBeforeUse()
    {
        var answer = MessageDialog.Show(this, File is null ? Strings.ListSaveNewText : Strings.ListSaveFirstText, Strings.ListTitle,
            DialogKind.Question, (Strings.ListSave, DialogResult.Yes), (Strings.Cancel, DialogResult.Cancel));
        return answer == DialogResult.Yes && Save(saveAs: false);
    }
}
