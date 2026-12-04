namespace LabelPrinter;

/// <summary>
/// What goes on the label: the size chosen, the content with variables filled in, and drawing the preview
/// from it.
/// </summary>
public sealed partial class MainForm
{
    private void ApplySizeChoice()
    {
        if (_size.SelectedItem is not SizeChoice s) return;
        foreach (var item in _customSizeItems)
            item.Visible = s.IsCustom;
        // A saved size can be removed; only a custom one saved.
        _removeSizeButton!.Visible = s.Saved;
        if (!s.IsCustom)
        {
            _loading = true;
            _widthMm.Value = Math.Clamp((decimal)Math.Round(s.WidthMm, 1), _widthMm.Minimum, _widthMm.Maximum);
            _heightMm.Value = Math.Clamp((decimal)Math.Round(s.HeightMm, 1), _heightMm.Minimum, _heightMm.Maximum);
            _loading = false;
        }
        UpdatePreview();
    }

    /// <summary>
    /// The label as it will print: variables filled in for the given copy's counter, moment and list row
    /// (by default: the previewed row's first copy, now).
    /// </summary>
    /// <param name="codeProblem">Why the code is not on the label when the app arranges it, or null.</param>
    private LabelScene CurrentScene(out string? codeProblem, int? counter = null, DateTime? now = null,
        IReadOnlyDictionary<string, string>? row = null)
    {
        // The preview shows the row being browsed, numbered as that row's first copy will print (along the
        // rows chosen and their copies; a row not chosen shows the first number).
        int nr = counter ?? (int)_counterStart.Value + (_data is { } data
            ? Math.Max(0, ListPicks.Plan(data.Rows, PickedRows(), CopiesColumn, (int)_copies.Value).IndexOf(_dataRow))
            : 0);
        return CurrentDocument().ToScene(now ?? DateTime.Now, nr, row ?? PreviewRow, out codeProblem);
    }

    /// <summary>True if a text or code on the label has {counter}, so every copy is different.</summary>
    private bool UsesCounter => CurrentDocument().Elements.Any(e => e switch
    {
        TextElement t => LabelVariables.UsesCounter(t.Text),
        CodeElement c => LabelVariables.UsesCounter(c.Data),
        _ => false,
    });

    private void UpdatePreview()
    {
        if (_font.SelectedItem is null) return;
        var old = _label;
        _label = LabelRenderer.Render(CurrentScene(out var layoutProblem), out var drawProblem);
        _codeProblemText = layoutProblem ?? drawProblem;
        UpdateLayers();
        UpdateFormatTab();
        old?.Dispose();
        _counterStart.Enabled = UsesCounter;
        _codeProblem.Text = _codeProblemText ?? "";
        _codeProblem.Visible = _codeProblemText is not null;
        _sizeLabel.Text = string.Format(Strings.SizeStatus, _widthMm.Value.ToString("0.#"), _heightMm.Value.ToString("0.#"),
            _label.Width, _label.Height);
        LayoutPreview(); // the label's size may have changed
    }
}
