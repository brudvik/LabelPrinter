namespace LabelPrinter;

/// <summary>
/// The picture card's tools for the picture on the label: how light it prints (lifting or lowering its greys,
/// which for a logo moves where grey tips over to black), cutting it to a part, and taking away a light
/// background. Brightness is a setting of the element; cutting and the background change the stored picture.
/// </summary>
public sealed partial class MainForm
{
    private readonly NumberBox _pictureBrightness = Num(-100, 100, 0, 0);
    private readonly ModernButton _pictureCrop = new(), _pictureBackground = new();
    private Control? _pictureTools;

    /// <summary>The row of tools under the picture's buttons: Crop, Remove background, and the brightness.</summary>
    private Control BuildPictureTools()
    {
        _pictureCrop.Text = Strings.PictureCrop;
        _pictureCrop.Image = _icons.Glyph(Icons.Crop);
        _pictureCrop.Margin = new Padding(0, Px(6), Px(8), 0);
        _pictureCrop.Click += (_, _) => CropPicture();
        _pictureBackground.Text = Strings.PictureBackground;
        _pictureBackground.Image = _icons.Glyph(Icons.Eraser);
        _pictureBackground.Margin = new Padding(0, Px(6), 0, 0);
        new ToolTip().SetToolTip(_pictureBackground, Strings.PictureBackgroundTip);
        _pictureBackground.Click += (_, _) => EditPicture(PictureEdits.RemoveBackground);

        _pictureBrightness.Increment = 10;
        _pictureBrightness.Width = Px(64);
        var brightness = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, Px(8), 0, 0) };
        var caption = new Label { Text = Strings.PictureBrightness, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, Px(8), 0) };
        new ToolTip().SetToolTip(_pictureBrightness, Strings.PictureBrightnessTip);
        brightness.Controls.AddRange([caption, _pictureBrightness]);

        var tools = new FlowLayoutPanel { AutoSize = true, WrapContents = true, FlowDirection = FlowDirection.LeftToRight, Margin = Padding.Empty };
        tools.Controls.AddRange([_pictureCrop, _pictureBackground]);
        tools.SetFlowBreak(_pictureBackground, true);
        tools.Controls.Add(brightness);
        _pictureTools = tools;
        return tools;
    }

    /// <summary>Asks which part of the picture to keep, and keeps it.</summary>
    private void CropPicture()
    {
        if (_picture is not { } picture) return;
        Rectangle area;
        // The dialog gets its own copy: a print in the background may be drawing the label's picture.
        Bitmap copy;
        lock (picture) copy = new Bitmap(picture);
        using (copy)
        using (var dialog = new CropDialog(copy))
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            area = dialog.Area;
        }
        if (area == new Rectangle(Point.Empty, picture.Size)) return; // the whole picture: nothing to do
        EditPicture(p => PictureEdits.Crop(p, area));
    }

    /// <summary>Replaces the picture on the label by <paramref name="edit"/> of it (one undo step).</summary>
    private void EditPicture(Func<Image, byte[]> edit)
    {
        if (_picture is not { } picture) return;
        byte[] png;
        lock (picture) png = edit(picture); // a print in the background may be drawing it
        SetPicture(Convert.ToBase64String(png));
    }

    /// <summary>The tools can be used only with a picture.</summary>
    private void UpdatePictureTools()
    {
        if (_pictureTools is null) return;
        _pictureCrop.Enabled = _pictureBackground.Enabled = _pictureBrightness.Enabled = _picture is not null;
    }
}
