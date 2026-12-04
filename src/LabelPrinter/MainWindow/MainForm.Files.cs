namespace LabelPrinter;

/// <summary>
/// New, open and save for .label files, the question about unsaved changes, and files dropped on the window.
/// </summary>
public sealed partial class MainForm
{
    private string? _currentFile;                // the .label file on screen, if any
    private LabelDocument? _savedDocument;       // that file's content as last opened or saved
    private bool _discardOnClose;                // "don't save" was chosen when closing
    private readonly string? _openAtStart;       // a file given on the command line

    /// <summary>
    /// Whether closing the label would lose work. A label that is not a file yet counts once it has
    /// something of its own: more than one text, a text that is not the sample, or anything else (but not
    /// a template left as it was).
    /// </summary>
    private bool HasUnsavedWork
    {
        get
        {
            if (_currentFile is not null) return IsModified;
            if (IsUntouchedTemplate) return false;
            var elements = CurrentDocument().Elements;
            return elements.Count > 1 || elements.Any(e => e is not TextElement t
                || (!string.IsNullOrWhiteSpace(t.Text) && !Localization.IsSampleText(t.Text)));
        }
    }

    /// <summary>Before closing the label: offers to save unsaved work. Returns false if the user cancelled.</summary>
    private bool ConfirmDiscard()
    {
        if (!HasUnsavedWork) return true;

        var answer = MessageDialog.AskSave(this, ShownTitle); // the name on its tab, also for a label not saved yet
        return answer switch
        {
            DialogResult.Yes => Save(),
            DialogResult.No => true,
            _ => false,
        };
    }

    private void OpenLabel()
    {
        using var dlg = new OpenFileDialog { Filter = Strings.FileFilter, InitialDirectory = SuggestedFolder() };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            OpenFile(dlg.FileName);
    }

    /// <summary>
    /// Opens a label file: in a new tab, or in the shown one if nothing there would be lost; a file already
    /// open just shows its tab.
    /// </summary>
    private void OpenFile(string path)
    {
        if (SlotWithFile(path) is int open and >= 0)
        {
            SwitchToSlot(open);
            return;
        }
        if (!File.Exists(path))
        {
            _settings.RecentFiles.RemoveAll(f => string.Equals(f, path, StringComparison.OrdinalIgnoreCase));
            RebuildRecentMenu();
            MessageDialog.Warning(this, string.Format(Strings.FileNotFound, path), Strings.OpenFailed);
            return;
        }

        LabelDocument doc;
        try
        {
            doc = LabelDocument.Load(path);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageDialog.Error(this, ex.Message, Strings.OpenFailed);
            return;
        }

        MakeRoomForLabel();
        string? warning = ApplyDocument(doc, path);
        _currentFile = path;
        ResetUndo();
        _savedDocument = CurrentDocument(); // as shown, e.g. after a missing font was replaced
        _settings.AddRecentFile(path);
        RebuildRecentMenu();
        UpdateTitle();
        _messageLabel.Text = warning ?? string.Format(Strings.Opened, Path.GetFileName(path));
    }

    private bool Save() => _currentFile is null ? SaveAs() : SaveTo(_currentFile);

    private bool SaveAs()
    {
        using var dlg = new SaveFileDialog
        {
            Filter = Strings.FileFilter,
            DefaultExt = LabelDocument.FileExtension.TrimStart('.'),
            AddExtension = true,
            InitialDirectory = SuggestedFolder(),
            FileName = _currentFile is null ? SuggestedFileName() : Path.GetFileName(_currentFile),
        };
        return dlg.ShowDialog(this) == DialogResult.OK && SaveTo(dlg.FileName);
    }

    private bool SaveTo(string path)
    {
        try
        {
            var doc = CurrentDocument();
            doc.Save(path);
            _currentFile = path;
            _savedDocument = doc;
            _settings.AddRecentFile(path);
            RebuildRecentMenu();
            UpdateTitle();
            _messageLabel.Text = string.Format(Strings.Saved, Path.GetFileName(path));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageDialog.Error(this, ex.Message, Strings.SaveFailed);
            return false;
        }
    }

    /// <summary>The first line of the text, made safe as a file name.</summary>
    private string SuggestedFileName()
    {
        string first = LabelDocument.NormalizeText(_text.Text).Split((char)10)[0].Trim();
        foreach (char c in Path.GetInvalidFileNameChars())
            first = first.Replace(c.ToString(), "");
        if (first.Length > 40) first = first[..40].Trim();
        return first.Length > 0 ? first : Strings.Untitled;
    }

    private string SuggestedFolder()
    {
        string? recent = _currentFile ?? _settings.RecentFiles.FirstOrDefault();
        string? folder = recent is null ? null : Path.GetDirectoryName(recent);
        return folder is not null && Directory.Exists(folder)
            ? folder
            : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }

    /// <summary>The .label file being dragged onto the window, if it is one.</summary>
    private static string? DraggedLabelFile(DragEventArgs e) =>
        e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files
        && files[0].EndsWith(LabelDocument.FileExtension, StringComparison.OrdinalIgnoreCase)
            ? files[0]
            : null;

    /// <summary>
    /// Another start of the app handed over <paramref name="file"/> (null: none, just come forward): the
    /// window comes forward and the file opens in a tab, or its tab is shown if it is open already.
    /// </summary>
    private void OpenFromOtherStart(string? file)
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        if (file is not null && !_printing) OpenFile(file);
    }
}
