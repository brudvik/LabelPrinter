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
        };
        var text = (basis.MainText ?? new TextElement()) with
        {
            Text = LabelDocument.NormalizeText(_text.Text),
            FontFamily = _font.SelectedItem as string ?? "Arial",
            FontSizePt = _fontSize.Value,
            AutoFit = _autoFit.Checked,
            Bold = _bold.Checked,
            HAlign = _hAlign.Selected,
            VAlign = _vAlign.Selected,
        };
        var code = SelectedCodeType == CodeType.None ? null
            : (basis.MainCode ?? new CodeElement()) with { CodeType = SelectedCodeType, Data = _codeData.Text.Trim() };
        var picture = _pictureData is null ? null
            : (basis.MainPicture ?? new PictureElement()) with { Picture = _pictureData, Dither = _pictureDither.Checked };
        return basis.WithMain(text, code, picture);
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
        var text = d.MainText ?? new TextElement();
        try
        {
            var size = _size.Items.Cast<SizeChoice>().FirstOrDefault(c => SizeKey(c) == d.LabelSize);
            _size.SelectedItem = size ?? _size.Items[0];
            _widthMm.Value = Clamp(d.WidthMm, _widthMm);
            _heightMm.Value = Clamp(d.HeightMm, _heightMm);

            int f = _font.Items.IndexOf(text.FontFamily);
            if (f < 0)
            {
                f = Math.Max(0, _font.Items.IndexOf("Arial"));
                warning = string.Format(Strings.FontMissing, text.FontFamily, _font.Items[f]);
            }
            _font.SelectedIndex = f;
            _fontSize.Value = Clamp(text.FontSizePt, _fontSize);
            _padding.Value = Clamp(d.PaddingMm, _padding);
            _autoFit.Checked = text.AutoFit;
            _bold.Checked = text.Bold;
            _border.Checked = d.Border;
            _rotate.Checked = d.Rotate90;
            _invert.Checked = d.Invert;
            // An unknown type (a file from a newer version) shows as no code rather than failing.
            // A QR code holding a Wi-Fi network shows as the Wi-Fi form.
            var code = d.MainCode;
            var codeType = code?.CodeType ?? CodeType.None;
            bool wifi = codeType == CodeType.QrCode && WifiCode.IsWifi(code!.Data);
            _codeType.SelectedItem = _codeType.Items.Cast<CodeChoice>().FirstOrDefault(c => c.Type == codeType && c.Wifi == wifi) ?? _codeType.Items[0];
            _codeData.Text = code?.Data ?? "";
            UpdateCodeField();
            _counterStart.Value = Clamp(d.CounterNext, _counterStart);
            SetDataFile(LabelDocument.ResolveDataFile(d.DataFile, labelPath));
            SetPicture(d.MainPicture?.Picture);
            _pictureDither.Checked = d.MainPicture?.Dither ?? true;
            _hAlign.Select(text.HAlign, notify: false);
            _vAlign.Select(text.VAlign, notify: false);
            _text.Text = LabelDocument.ForTextBox(text.Text);
            _text.SelectionStart = _text.TextLength;
            _fontSize.Enabled = !_autoFit.Checked;
        }
        finally
        {
            _loading = wasLoading;
        }
        if (!_loading) ApplySizeChoice(); // also redraws the preview
        return warning;
    }

    private bool IsModified => _currentFile is not null && _savedDocument != CurrentDocument();

    private string DocumentName => _currentFile is null ? Strings.Untitled : Path.GetFileNameWithoutExtension(_currentFile);

    private void UpdateTitle()
    {
        Text = $"{DocumentName}{(IsModified ? " *" : "")} – {Strings.AppTitle}";
        NoteChange();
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
