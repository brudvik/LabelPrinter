namespace LabelPrinter;

/// <summary>
/// The picture card: choosing a logo or photo, keeping it as the PNG stored in the .label file, and showing
/// what is on the label.
/// </summary>
public sealed partial class MainForm
{
    // The picture section: a logo or photo, kept as the PNG stored in the .label file and as an image to draw.
    private string? _pictureData;                 // base64 PNG, as saved; null for none
    private Image? _picture;                      // _pictureData decoded
    private readonly CheckBox _pictureDither = new() { AutoSize = true, Checked = true, Margin = new Padding(0, 4, 0, 0) };
    private readonly Label _pictureInfo = new() { AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
    private readonly ModernButton _pictureRemove = new();

    /// <summary>
    /// The picture section under the code: choose or remove a logo or photo, and how it becomes black and white.
    /// </summary>
    private Control BuildPictureSection()
    {
        _pictureCard = new Card(Strings.PictureHeader, Icons.Image, _icons, collapsible: true);
        var section = _pictureCard.Body;
        var open = new ModernButton { Text = Strings.PictureOpen, Image = _icons.Glyph(Icons.ImageAdd), Margin = new Padding(0, Px(2), Px(8), 0) };
        open.Click += (_, _) => ChoosePicture();
        var motif = new ModernButton { Text = Strings.MotifChoose, Image = _icons.Glyph(Icons.Sparkle), Margin = new Padding(0, Px(2), Px(8), 0) };
        new ToolTip().SetToolTip(motif, Strings.MotifChooseTip);
        motif.Click += (_, _) => ChooseMotif();
        _pictureRemove.Text = Strings.PictureRemove;
        _pictureRemove.Image = _icons.Glyph(Icons.Delete);
        _pictureRemove.Margin = new Padding(0, Px(2), 0, 0);
        _pictureRemove.Click += (_, _) => SetPicture(null);
        // Wraps to a second line when the column is narrow (large text), rather than running out of the card.
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = Padding.Empty };
        buttons.Controls.AddRange([open, motif, _pictureRemove]);
        section.Resize += (_, _) => buttons.MaximumSize = new Size(Math.Max(50, section.ClientSize.Width), 0);
        section.Controls.Add(buttons);
        var tools = BuildPictureTools();
        section.Resize += (_, _) => tools.MaximumSize = new Size(Math.Max(50, section.ClientSize.Width), 0);
        section.Controls.Add(tools);
        _pictureDither.Text = Strings.PictureDither;
        _pictureDither.Margin = new Padding(0, Px(10), 0, 0);
        new ToolTip().SetToolTip(_pictureDither, Strings.PictureDitherTip);
        section.Controls.Add(_pictureDither);
        _pictureInfo.ForeColor = Theme.TextSecondary;
        _pictureInfo.Margin = new Padding(0, Px(6), 0, 0);
        section.Controls.Add(_pictureInfo);
        section.Resize += (_, _) => _pictureInfo.MaximumSize = new Size(Math.Max(50, section.ClientSize.Width), 0);
        UpdatePictureSection();
        return _pictureCard;
    }

    /// <summary>Lets the user pick one of the app's motifs; it goes on the label as a crisp black-and-white picture.</summary>
    private void ChooseMotif()
    {
        if (PickMotif() is not string data) return;
        _pictureDither.Checked = false; // a drawing, not a photo: no dot patterns
        SetPicture(data);
    }

    /// <summary>The motif the user picks, as picture data, or null.</summary>
    private string? PickMotif()
    {
        using var dialog = new MotifDialog();
        return dialog.ShowDialog(this) == DialogResult.OK && dialog.ChosenKey is string key ? Motifs.PictureData(key) : null;
    }

    /// <summary>Lets the user pick a picture file; it is shrunk and kept in the label.</summary>
    private void ChoosePicture()
    {
        if (PickPictureFile() is string data) SetPicture(data);
    }

    /// <summary>A picture file the user picks, shrunk for the label, as picture data; null if none (errors are shown).</summary>
    private string? PickPictureFile()
    {
        using var dlg = new OpenFileDialog
        {
            Filter = Strings.PictureFilter,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return null;
        try
        {
            return Convert.ToBase64String(ImageDithering.ForLabel(dlg.FileName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageDialog.Error(this, ex.Message, Strings.PictureOpenFailed);
        }
        catch (Exception ex) when (ex is ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
        {
            // GDI+ reports a file it cannot decode as one of these, without a useful message.
            MessageDialog.Error(this, Strings.PictureNotAPicture, Strings.PictureOpenFailed);
        }
        return null;
    }

    /// <summary>
    /// Uses this picture (base64 PNG; null removes it). A stored picture that cannot be decoded is dropped,
    /// so a damaged file still opens.
    /// </summary>
    private void SetPicture(string? data)
    {
        // The old picture is left to the garbage collector, not disposed: a print running in the
        // background may still be drawing it.
        _picture = null;
        _pictureData = null;
        _picture = PictureCache.Get(data);
        if (_picture is not null) _pictureData = data;
        UpdatePictureSection();
        if (!_loading)
        {
            UpdatePreview();
            UpdateTitle();
        }
    }

    /// <summary>Shows whether there is a picture, and its size.</summary>
    private void UpdatePictureSection()
    {
        _pictureRemove.Enabled = _picture is not null;
        _pictureDither.Enabled = _picture is not null;
        UpdatePictureTools();
        _pictureInfo.Text = _picture is null ? Strings.PictureNone : string.Format(Strings.PictureInfo, _picture.Width, _picture.Height);
        UpdateCards();
    }
}
