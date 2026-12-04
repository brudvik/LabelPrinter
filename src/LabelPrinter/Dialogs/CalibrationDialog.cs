namespace LabelPrinter;

/// <summary>
/// Asks which ruler numbers sit at the label's left and right edges on the printed calibration label,
/// and works out how far off centre the roll is.
/// </summary>
public sealed class CalibrationDialog : AppDialog
{
    private readonly NumberBox _left = new() { Minimum = 0, Maximum = 48, DecimalPlaces = 1, Increment = 0.5m, Width = 80 };
    private readonly NumberBox _right = new() { Minimum = 0, Maximum = 48, DecimalPlaces = 1, Increment = 0.5m, Width = 80 };
    private readonly Label _result = new() { AutoSize = true, ForeColor = Theme.TextSecondary };

    /// <summary>
    /// The fine adjustment to use, in mm (+ moves the print to the right), measured against where the app
    /// places a label by default (against the head's right edge).
    /// </summary>
    public decimal OffsetMm => Math.Round((_left.Value + _right.Value) / 2m - _expectedCentre, 1);

    private readonly decimal _expectedCentre;

    /// <param name="model">The printer the ruler was printed on (the M110 unless given): where it puts a label.</param>
    public CalibrationDialog(float labelWidthMm, PrinterModel? model = null) : base(Strings.CalTitle)
    {
        model ??= PrinterModel.M110;
        // Where the edges should be with the default placement.
        float w = model.PrintWidthMm(labelWidthMm);
        float left = model.DefaultLeftMm(w);
        _expectedCentre = (decimal)(left + w / 2f);
        _left.Value = (decimal)left;
        _right.Value = (decimal)(left + w);

        var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var intro = new Label
        {
            AutoSize = true, MaximumSize = new Size(S(380), 0), Margin = new Padding(0, 0, 0, S(12)),
            Text = Strings.CalIntro,
        };
        grid.Controls.Add(intro, 0, 0);
        grid.SetColumnSpan(intro, 2);

        Label Caption(string t) => new() { Text = t, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 12, 4) };
        grid.Controls.Add(Caption(Strings.CalLeft), 0, 1);
        grid.Controls.Add(_left, 1, 1);
        grid.Controls.Add(Caption(Strings.CalRight), 0, 2);
        grid.Controls.Add(_right, 1, 2);
        grid.Controls.Add(_result, 0, 3);
        grid.SetColumnSpan(_result, 2);
        _result.Margin = new Padding(0, S(10), 0, 0);

        SetContent(grid);
        AddButton(Strings.Apply, DialogResult.OK);
        AddButton(Strings.Cancel, DialogResult.Cancel);

        _left.ValueChanged += (_, _) => ShowResult();
        _right.ValueChanged += (_, _) => ShowResult();
        ShowResult();
    }

    private void ShowResult()
    {
        decimal width = _right.Value - _left.Value;
        _result.Text = string.Format(Strings.CalResult, width.ToString("0.#"), OffsetMm.ToString("+0.0;-0.0;0"));
    }
}
