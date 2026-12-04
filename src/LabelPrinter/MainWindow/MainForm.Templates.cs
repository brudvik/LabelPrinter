namespace LabelPrinter;

/// <summary>
/// New labels from templates: every new label (Ctrl+N, the New button) starts in the template picker, with
/// the blank label chosen, and File → Save as template keeps the label on screen as a template of the user's own.
/// </summary>
public sealed partial class MainForm
{
    private TemplateLibrary _templates = new();   // replaced only by debug snapshots, with a test folder

    /// <summary>
    /// The label as a template put it in the window, until the user changes it; null when the label did
    /// not come from a template. An untouched template counts as nothing to save, like the sample text.
    /// </summary>
    private LabelDocument? _templateStart;

    /// <summary>A new label: the user picks a template (or the blank label) first.</summary>
    private void NewLabel()
    {
        LabelTemplate? chosen;
        using (var dialog = new TemplateDialog(_templates, new SizeF((float)_widthMm.Value, (float)_heightMm.Value), _icons))
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            chosen = dialog.Chosen;
        }
        if (chosen is null) return;
        MakeRoomForLabel(); // a new tab, unless the shown one holds nothing to lose

        _currentFile = null;
        _savedDocument = null;
        string sizeKey = _size.SelectedItem is SizeChoice s ? SizeKey(s) : LabelDocument.CustomSize;
        if (chosen.DocumentFor(sizeKey, _widthMm.Value, _heightMm.Value) is LabelDocument doc)
        {
            string? warning = ApplyDocument(doc);
            _templateStart = CurrentDocument();
            _messageLabel.Text = warning ?? "";
        }
        else
        {
            // The blank label: the text goes, the size and formatting stay.
            _text.Clear();
            _templateStart = null;
        }
        ResetUndo();
        UpdateTitle();
        _text.Focus();
    }

    /// <summary>True when the label is still exactly as a template made it.</summary>
    private bool IsUntouchedTemplate => _templateStart is not null && _templateStart == CurrentDocument();

    /// <summary>Saves the label on screen as a template of the user's own, under a name they give.</summary>
    private void SaveAsTemplate()
    {
        string suggestion = _currentFile is null ? "" : Path.GetFileNameWithoutExtension(_currentFile);
        string name;
        using (var prompt = new TextPromptDialog(Strings.TplSaveTitle, Strings.TplSavePrompt, Strings.TplSaveHint,
                   Strings.TplSave, suggestion, TemplateLibrary.ProblemWithName))
        {
            if (prompt.ShowDialog(this) != DialogResult.OK) return;
            name = prompt.Value;
        }
        if (_templates.Exists(name) && !MessageDialog.Confirm(this, string.Format(Strings.TplReplace, name),
                Strings.TplSaveTitle, Strings.TplReplaceButton, Strings.Cancel, DialogKind.Warning))
            return;

        try
        {
            _templates.Save(name, CurrentDocument());
            _messageLabel.Text = string.Format(Strings.TplSaved, name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageDialog.Error(this, ex.Message, Strings.TplSaveFailed);
        }
    }
}
