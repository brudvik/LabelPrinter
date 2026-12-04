namespace LabelPrinter;

/// <summary>
/// The part of the main window that opens the list window (see <see cref="ListDialog"/>): the list shown as a
/// table to tick rows and correct cells in, before previewing or printing. What is chosen there goes into the
/// list card (the rows as "1-5, 8") and the label (the changed cells), so it is saved and can be undone.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>
    /// Shows the list in the list window (opening a list file first if there is none). Printing from there
    /// prints as the Print button does.
    /// </summary>
    private async Task OpenListWindow()
    {
        if (_dataFile is null)
        {
            OpenDataFile(); // which shows the list window once the file is read
            return;
        }
        // Read again: the file may have changed since it was opened.
        ReloadData(showErrors: true);
        UpdateDataSection();
        if (_dataRaw is null || _dataFile is null) return;

        string file;
        DataEdits? edits;
        IReadOnlyList<int> chosen;
        DialogResult result;
        using (var dlg = new ListDialog(_dataFile, _dataRaw, _dataEdits, PickedRows(), PickListFile,
                   (data, rows) => BuildRun(data, rows),
                   (data, rows) => ListPicks.Plan(data.Rows, rows, CopiesColumn, (int)_copies.Value).Count))
        {
            result = dlg.ShowDialog(this);
            (file, edits, chosen) = (dlg.File, dlg.Edits, dlg.Chosen);
        }
        if (result is not (DialogResult.OK or DialogResult.Yes)) return;

        if (!string.Equals(file, _dataFile, StringComparison.OrdinalIgnoreCase))
        {
            // Another list was opened in the window: as opening it from the card.
            SetDataPicks(null, null);
            _dataEdits = null;
            SetDataFile(file, showErrors: true);
            if (_data is { } opened && ListPicks.GuessCopiesColumn(opened.Columns) is { } column) SetDataPicks(null, column);
        }
        _dataEdits = edits;
        if (_dataRaw is { } raw)
        {
            _data = raw.WithEdits(_dataEdits);
            SetDataPicks(ListPicks.FormatRows(chosen, raw.Rows.Count), _copiesColumn);
        }
        UpdateDataSection();
        UpdatePreview();
        UpdateTitle();
        if (result == DialogResult.Yes) await PrintClicked();
    }

    /// <summary>Asks for a list file (CSV or Excel), starting in the current list's folder.</summary>
    private string? PickListFile()
    {
        string? folder = _dataFile is not null ? Path.GetDirectoryName(_dataFile) : null;
        using var dlg = new OpenFileDialog
        {
            Filter = Strings.DataFilter,
            InitialDirectory = folder is not null && Directory.Exists(folder) ? folder : SuggestedFolder(),
        };
        return dlg.ShowDialog(this) == DialogResult.OK ? dlg.FileName : null;
    }
}
