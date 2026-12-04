namespace LabelPrinter;

/// <summary>
/// The part of the list card that says what prints from the list: which rows ("1-5, 8", blank for all),
/// how many of each (the same for all, or a number from one of the list's columns), and how many labels
/// that makes. Both are kept in the label file with the list.
/// </summary>
public sealed partial class MainForm
{
    private readonly TableLayoutPanel _dataPicks = new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Dock = DockStyle.Fill, Margin = Padding.Empty,
    };
    private readonly TextBox _dataRowsBox = new();
    private readonly SearchDropDown _copiesColumnBox = new() { Dock = DockStyle.Fill };
    private readonly Label _dataPlan = new() { AutoSize = true };
    private string? _copiesColumn;   // the column the copies come from; null: the Copies field, the same for every row
    private bool _fillingPicks;      // the fields are being filled by the app, not changed by the user

    /// <summary>The row field, the copies choice and the count of labels, under the list's description.</summary>
    private Control BuildDataPicks()
    {
        _dataRowsBox.PlaceholderText = Strings.DataRowsAll;
        _copiesColumnBox.Font = Font;
        _copiesColumnBox.Height = _copiesColumnBox.FittingHeight;
        _dataPlan.ForeColor = Theme.TextSecondary;
        _dataPlan.Margin = new Padding(0, Px(6), 0, 0);
        void Caption(string text) =>
            _dataPicks.Controls.Add(new Label { Text = text, AutoSize = true, Margin = new Padding(0, Px(8), 0, Px(3)) });
        Caption(Strings.DataRows);
        _dataPicks.Controls.Add(new FieldFrame(_dataRowsBox) { Dock = DockStyle.Fill });
        Caption(Strings.DataCopiesFrom);
        _dataPicks.Controls.Add(_copiesColumnBox);
        _dataPicks.Controls.Add(_dataPlan);
        _dataPicks.Resize += (_, _) => _dataPlan.MaximumSize = new Size(Math.Max(50, _dataPicks.ClientSize.Width), 0);

        _dataRowsBox.TextChanged += (_, _) => DataPicksChanged();
        _copiesColumnBox.SelectedIndexChanged += (_, _) =>
        {
            if (_fillingPicks) return;
            _copiesColumn = _copiesColumnBox.SelectedIndex > 0 ? _copiesColumnBox.SelectedItem as string : null;
            DataPicksChanged();
        };
        return _dataPicks;
    }

    /// <summary>The rows chosen to print (0-based), or none when the field cannot be read.</summary>
    private List<int> PickedRows() => _data is { } d ? ListPicks.ParseRows(_dataRowsBox.Text, d.Rows.Count) ?? [] : [];

    /// <summary>The list column the copies of each row come from, if it is one of the list's columns.</summary>
    private string? CopiesColumn =>
        _copiesColumn is { } c && _data?.Columns.Contains(c, StringComparer.OrdinalIgnoreCase) == true ? c : null;

    /// <summary>Puts saved (or new) choices in the fields: the rows text and the copies column.</summary>
    private void SetDataPicks(string? rows, string? copiesColumn)
    {
        _fillingPicks = true;
        try
        {
            _dataRowsBox.Text = rows ?? "";
            _copiesColumn = copiesColumn;
        }
        finally { _fillingPicks = false; }
        UpdateDataPicks();
    }

    private void DataPicksChanged()
    {
        if (_fillingPicks) return;
        UpdateDataPicks();
        if (_loading) return;
        UpdatePreview();
        UpdateTitle();
    }

    /// <summary>Shows the choices for the list as read now, and how many labels they make (or why none).</summary>
    private void UpdateDataPicks()
    {
        _dataPicks.Visible = _data is { Rows.Count: > 0 };
        if (_data is not { Rows.Count: > 0 } data) return;

        _fillingPicks = true;
        try
        {
            // The columns may have changed since the list was last read: fill the choice afresh, keeping the column.
            _copiesColumnBox.Items.Clear();
            _copiesColumnBox.Items.Add(Strings.DataCopiesSame);
            _copiesColumnBox.Items.AddRange([.. data.Columns]);
            int at = CopiesColumn is { } c ? data.Columns.ToList().FindIndex(x => x.Equals(c, StringComparison.OrdinalIgnoreCase)) + 1 : 0;
            _copiesColumnBox.SelectedIndex = at;
        }
        finally { _fillingPicks = false; }

        var picked = ListPicks.ParseRows(_dataRowsBox.Text, data.Rows.Count);
        int labels = picked is null ? 0 : ListPicks.Plan(data.Rows, picked, CopiesColumn, (int)_copies.Value).Count;
        _dataPlan.ForeColor = picked is null || labels == 0 ? _codeProblem.ForeColor : Theme.TextSecondary;
        _dataPlan.Text = picked is null ? string.Format(Strings.DataRowsInvalid, data.Rows.Count)
            : string.Format(Strings.DataPlan, labels, picked.Count);
    }
}
