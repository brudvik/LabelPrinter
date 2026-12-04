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
    private LabelContent CurrentContent(int? counter = null, DateTime? now = null,
        IReadOnlyDictionary<string, string>? row = null)
    {
        // The preview shows the row being browsed, numbered as that row's first copy will be.
        int nr = counter ?? (int)_counterStart.Value + _dataRow * (int)_copies.Value;
        var when = now ?? DateTime.Now;
        row ??= PreviewRow;
        return RawContent() with
        {
            Text = LabelVariables.Expand(LabelDocument.NormalizeText(_text.Text), when, nr, fields: row),
            CodeData = LabelVariables.Expand(_codeData.Text, when, nr, fields: row),
        };
    }

    /// <summary>True if the text or the code has {counter}, so every copy is different.</summary>
    private bool UsesCounter => LabelVariables.UsesCounter(_text.Text) || LabelVariables.UsesCounter(_codeData.Text);

    /// <summary>The label settings as typed, variables not yet filled in.</summary>
    private LabelContent RawContent() => new(
        Text: _text.Text.Replace("\r\n", "\n"),
        FontFamily: _font.SelectedItem as string ?? "Arial",
        Bold: _bold.Checked,
        FontSizePt: (float)_fontSize.Value,
        AutoFit: _autoFit.Checked,
        HAlign: (StringAlignment)_hAlign.Selected,
        VAlign: (StringAlignment)_vAlign.Selected,
        PaddingMm: (float)_padding.Value,
        Border: _border.Checked,
        Invert: _invert.Checked,
        Rotate90: _rotate.Checked,
        CodeType: SelectedCodeType,
        CodeData: _codeData.Text,
        Picture: _picture,
        Dither: _pictureDither.Checked);

    private void UpdatePreview()
    {
        if (_font.SelectedItem is null) return;
        var old = _label;
        _label = LabelRenderer.Render((float)_widthMm.Value, (float)_heightMm.Value, CurrentContent(), out _codeProblemText);
        old?.Dispose();
        _counterStart.Enabled = UsesCounter;
        _codeProblem.Text = _codeProblemText ?? "";
        _codeProblem.Visible = _codeProblemText is not null;
        _sizeLabel.Text = string.Format(Strings.SizeStatus, _widthMm.Value.ToString("0.#"), _heightMm.Value.ToString("0.#"),
            _label.Width, _label.Height);
        LayoutPreview(); // the label's size may have changed
    }
}
