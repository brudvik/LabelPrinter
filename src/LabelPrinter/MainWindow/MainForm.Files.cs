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
    /// Before replacing the label: offers to save unsaved work. Returns false if the user cancelled.
    /// A label that is not a file yet counts as unsaved once it has text of its own.
    /// </summary>
    private bool ConfirmDiscard()
    {
        bool unsaved = _currentFile is null
            ? !string.IsNullOrWhiteSpace(_text.Text) && !Localization.IsSampleText(_text.Text)
            : IsModified;
        if (!unsaved) return true;

        var answer = MessageDialog.AskSave(this, DocumentName);
        return answer switch
        {
            DialogResult.Yes => Save(),
            DialogResult.No => true,
            _ => false,
        };
    }

    /// <summary>A new, empty label with the same size and formatting.</summary>
    private void NewLabel()
    {
        if (!ConfirmDiscard()) return;
        _currentFile = null;
        _savedDocument = null;
        _text.Clear();
        ResetUndo();
        UpdateTitle();
        _text.Focus();
    }

    private void OpenLabel()
    {
        if (!ConfirmDiscard()) return;
        using var dlg = new OpenFileDialog { Filter = Strings.FileFilter, InitialDirectory = SuggestedFolder() };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            OpenFile(dlg.FileName);
    }

    /// <summary>Opens a label file. Call ConfirmDiscard first.</summary>
    private void OpenFile(string path)
    {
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
}
