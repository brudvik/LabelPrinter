namespace LabelPrinter;

/// <summary>
/// The label as a document: reading it from the window and showing one in it, the window title, and
/// undo and redo (snapshots of the whole label).
/// </summary>
public sealed partial class MainForm
{
    // Undo and redo: snapshots of the whole label. Every change ends in UpdateTitle, which records it.
    private UndoHistory<LabelDocument>? _history;      // created once the window has loaded its label
    private bool _rebasing;                            // a change the user did not make (counter after printing)
    private readonly List<ToolStripItem> _undoCommands = [];
    private readonly List<ToolStripItem> _redoCommands = [];

    // The label last shown in the window: its elements (with their boxes) and whether the app arranges them.
    // The window's controls edit its main text, code and picture; everything else on it is kept as it is.
    private LabelDocument _arrangement = new();

    // Which text, code and picture the cards and the font toolbar edit (the one last chosen on the label).
    private EditTargets _editing;

    /// <summary>The label as the window shows it now.</summary>
    private LabelDocument CurrentDocument()
    {
        var basis = _arrangement with
        {
            LabelSize = _size.SelectedItem is SizeChoice c ? SizeKey(c) : new LabelDocument().LabelSize,
            WidthMm = _widthMm.Value,
            HeightMm = _heightMm.Value,
            PaddingMm = _padding.Value,
            Border = _border.Checked,
            Rotate90 = _rotate.Checked,
            Invert = _invert.Checked,
            CounterNext = (int)_counterStart.Value,
            DataFile = _dataFile,
            DataRows = _dataFile is null || string.IsNullOrWhiteSpace(_dataRowsBox.Text) ? null : _dataRowsBox.Text.Trim(),
            CopiesColumn = _dataFile is null ? null : _copiesColumn,
            DataEdits = _dataFile is null ? null : _dataEdits,
        };
        var text = (basis.Nth<TextElement>(_editing.Text) ?? new TextElement()) with
        {
            Text = LabelDocument.NormalizeText(_text.Text),
            FontFamily = _font.SelectedItem as string ?? "Arial",
            FontSizePt = _fontSize.Value,
            AutoFit = _autoFit.Checked,
            Bold = _bold.Checked,
            Italic = _italic.Checked,
            Underline = _underline.Checked,
            Inverted = _textOnBlack.Checked,
            LineSpacing = _lineSpacing.Value,
            LetterSpacing = _letterSpacing.Value,
            HAlign = _hAlign.Selected,
            VAlign = _vAlign.Selected,
        };
        var code = SelectedCodeType == CodeType.None ? null
            : (basis.Nth<CodeElement>(_editing.Code) ?? new CodeElement()) with { CodeType = SelectedCodeType, Data = _codeData.Text.Trim() };
        var picture = _pictureData is null ? null
            : (basis.Nth<PictureElement>(_editing.Picture) ?? new PictureElement()) with
            {
                Picture = _pictureData, Dither = _pictureDither.Checked, Brightness = (int)_pictureBrightness.Value,
            };
        return basis.WithEdited(text, code, picture, _editing);
    }

    /// <summary>Shows a label in the window. Returns a warning if something could not be used as saved.</summary>
    /// <param name="labelPath">The .label file the document came from, to find a list moved along with it.</param>
    private string? ApplyDocument(LabelDocument d, string? labelPath = null)
    {
        string? warning = null;
        bool wasLoading = _loading;
        _loading = true;
        _arrangement = d;
        if (IndexOf(d, _selection) < 0) _selection = null; // the chosen element is not on this label
        UpdateArrangeCommands();
        try
        {
            var size = _size.Items.Cast<SizeChoice>().FirstOrDefault(c => SizeKey(c) == d.LabelSize);
            // A size this printer's list does not have (made for another printer): kept as a custom size.
            _size.SelectedItem = size ?? CustomSizeChoice;
            _widthMm.Value = Clamp(d.WidthMm, _widthMm);
            _heightMm.Value = Clamp(d.HeightMm, _heightMm);
            _padding.Value = Clamp(d.PaddingMm, _padding);
            _border.Checked = d.Border;
            _rotate.Checked = d.Rotate90;
            _invert.Checked = d.Invert;
            _counterStart.Value = Clamp(d.CounterNext, _counterStart);
            _dataEdits = d.DataEdits;
            SetDataFile(LabelDocument.ResolveDataFile(d.DataFile, labelPath));
            SetDataPicks(d.DataRows, d.CopiesColumn);
            warning = FillCards(d);
        }
        finally
        {
            _loading = wasLoading;
        }
        if (!_loading) ApplySizeChoice(); // also redraws the preview
        return warning;
    }

    /// <summary>
    /// Fills the cards and the font toolbar from the text, code and picture they edit on <paramref name="d"/>
    /// (the first of each kind if the one edited before is gone). Returns a warning for a missing font.
    /// </summary>
    private string? FillCards(LabelDocument d)
    {
        string? warning = null;
        int Fit(int n, int count) => Math.Clamp(n, 0, Math.Max(0, count - 1));
        _editing = new EditTargets(
            Fit(_editing.Text, d.Elements.OfType<TextElement>().Count()),
            Fit(_editing.Code, d.Elements.OfType<CodeElement>().Count()),
            Fit(_editing.Picture, d.Elements.OfType<PictureElement>().Count()),
            Fit(_editing.Shape, d.Elements.OfType<ShapeElement>().Count()));
        var text = d.Nth<TextElement>(_editing.Text) ?? new TextElement();
        int f = _font.Items.IndexOf(text.FontFamily);
        if (f < 0)
        {
            f = Math.Max(0, _font.Items.IndexOf("Arial"));
            warning = string.Format(Strings.FontMissing, text.FontFamily, _font.Items[f]);
        }
        _font.SelectedIndex = f;
        _fontSize.Value = Clamp(text.FontSizePt, _fontSize);
        _autoFit.Checked = text.AutoFit;
        _bold.Checked = text.Bold;
        _italic.Checked = text.Italic;
        _underline.Checked = text.Underline;
        _textOnBlack.Checked = text.Inverted;
        _lineSpacing.Value = Clamp(text.LineSpacing, _lineSpacing);
        _letterSpacing.Value = Clamp(text.LetterSpacing, _letterSpacing);
        // An unknown type (a file from a newer version) shows as no code rather than failing.
        // A QR code holding a Wi-Fi network shows as the Wi-Fi form.
        var code = d.Nth<CodeElement>(_editing.Code);
        var codeType = code?.CodeType ?? CodeType.None;
        bool wifi = codeType == CodeType.QrCode && WifiCode.IsWifi(code!.Data);
        _codeType.SelectedItem = _codeType.Items.Cast<CodeChoice>().FirstOrDefault(c => c.Type == codeType && c.Wifi == wifi) ?? _codeType.Items[0];
        _codeData.Text = code?.Data ?? "";
        UpdateCodeField();
        var picture = d.Nth<PictureElement>(_editing.Picture);
        SetPicture(picture?.Picture);
        _pictureDither.Checked = picture?.Dither ?? true;
        _pictureBrightness.Value = Clamp(picture?.Brightness ?? 0, _pictureBrightness);
        _hAlign.Select(text.HAlign, notify: false);
        _vAlign.Select(text.VAlign, notify: false);
        _text.Text = LabelDocument.ForTextBox(text.Text);
        _text.SelectionStart = _text.TextLength;
        _fontSize.Enabled = !_autoFit.Checked;
        FillShapeCard(d);
        UpdateCards();
        UpdateElementCommands();
        return warning;
    }

    private bool IsModified => _currentFile is not null && _savedDocument != CurrentDocument();

    private string DocumentName => _currentFile is null ? Strings.Untitled : Path.GetFileNameWithoutExtension(_currentFile);

    private void UpdateTitle()
    {
        Text = $"{DocumentName}{(IsModified ? " *" : "")} – {Strings.AppTitle}";
        UpdateDocumentTabs();
        NoteChange();
        NoteSessionChange();
    }

    /// <summary>
    /// Records the label as it is now as an undo step, if it changed. Called from <see cref="UpdateTitle"/>,
    /// which every change to the label ends in.
    /// </summary>
    private void NoteChange()
    {
        if (_history is null || _loading) return;
        var now = CurrentDocument();
        if (_rebasing) _history.Rebase(now);
        else _history.Record(now, DateTime.UtcNow);
        UpdateUndoCommands();
    }

    /// <summary>Starts the undo history over from the label as shown (a new label, an opened file).</summary>
    private void ResetUndo()
    {
        var now = CurrentDocument();
        if (_history is null)
            // Only the text and code typed count as typing, which is merged into one step per word or so.
            _history = new UndoHistory<LabelDocument>(now, LabelDocument.DiffersOnlyInTyping);
        else
            _history.Reset(now);
        UpdateUndoCommands();
        UpdateCards(reset: true); // a new or opened label: open the cards it uses, close the rest
    }

    private void UndoClicked() => ShowHistoryState(_history?.Undo());
    private void RedoClicked() => ShowHistoryState(_history?.Redo());

    /// <summary>Puts a state from the history back in the window.</summary>
    private void ShowHistoryState(LabelDocument? state)
    {
        if (state is null) return;
        int caret = _text.SelectionStart;
        ApplyDocument(state, _currentFile);
        _text.SelectionStart = Math.Min(caret, _text.TextLength); // keep the cursor roughly where it was
        UpdatePreview();
        UpdateTitle(); // the history already holds this state, so this records nothing
    }

    private void UpdateUndoCommands()
    {
        foreach (var c in _undoCommands) c.Enabled = _history?.CanUndo == true;
        foreach (var c in _redoCommands) c.Enabled = _history?.CanRedo == true;
    }
}
