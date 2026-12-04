namespace LabelPrinter;

/// <summary>
/// The part of the main window that holds what prints from the list: which rows ("1-5, 8", none for all) and
/// how many of each (the Copies field, or a number from one of the list's columns). Both are chosen in the
/// list window (see MainForm.ListWindow.cs) and kept in the label file with the list.
/// </summary>
public sealed partial class MainForm
{
    private string? _dataRows;       // the rows ticked in the list window, as "1-5, 8"; null: every row
    private string? _copiesColumn;   // the column the copies come from; null: the Copies field, the same for every row

    /// <summary>The rows chosen to print (0-based), or none when the saved text cannot be read.</summary>
    private List<int> PickedRows() => _data is { } d ? ListPicks.ParseRows(_dataRows, d.Rows.Count) ?? [] : [];

    /// <summary>The list column the copies of each row come from, if it is one of the list's columns.</summary>
    private string? CopiesColumn => ColumnOf(_data, _copiesColumn);

    /// <summary><paramref name="column"/> if <paramref name="list"/> has it (any case), else null.</summary>
    private static string? ColumnOf(LabelData? list, string? column) =>
        column is { } c && list?.Columns.Contains(c, StringComparer.OrdinalIgnoreCase) == true ? c : null;

    /// <summary>Sets the rows and the copies column (as opened, or chosen in the list window).</summary>
    private void SetDataPicks(string? rows, string? copiesColumn)
    {
        _dataRows = string.IsNullOrWhiteSpace(rows) ? null : rows.Trim();
        _copiesColumn = copiesColumn;
        UpdateDataSection();
    }

    /// <summary>How many labels the list's chosen rows make (their copies counted).</summary>
    private int ListLabelCount() =>
        _data is { } d ? ListPicks.Plan(d.Rows, PickedRows(), CopiesColumn, (int)_copies.Value).Count : 0;
}
