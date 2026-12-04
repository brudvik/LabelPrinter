namespace LabelPrinter;

/// <summary>The groups templates are sorted in, in the template picker.</summary>
public enum TemplateCategory
{
    /// <summary>The blank label: not in a group, always first.</summary>
    None,

    /// <summary>Christmas, Easter, birthdays, weddings …: sorted with the coming holiday first.</summary>
    Holidays,
    Home,
    Kitchen,
    Office,
    Storage,
    Shop,

    /// <summary>Templates the user saved (Save as template).</summary>
    Mine,
}

/// <summary>
/// A starting point for a new label: a ready-made one that comes with the app, or one the user saved.
/// <para>
/// Built-in templates are made in code from the UI text (see <see cref="TemplateLibrary"/>), so their names,
/// descriptions and sample text follow the app's language. They fit any label size: the label keeps the size
/// chosen in the window. A user's template is a plain .label file in their templates folder, kept exactly as
/// saved, size included.
/// </para>
/// </summary>
/// <param name="Id">Unique and stable: "builtin:freezer", or "user:" and the file name.</param>
/// <param name="Name">What the picker shows under the label.</param>
/// <param name="Description">One line about what it is for, shown when it is chosen.</param>
/// <param name="Document">The label, or null for the blank label (which keeps the current formatting).</param>
/// <param name="FilePath">A user's template's file; null for a built-in one.</param>
public sealed record LabelTemplate(
    string Id,
    string Name,
    TemplateCategory Category,
    string Description,
    LabelDocument? Document,
    string? FilePath = null)
{
    /// <summary>The holiday a template is for, if it has a date (a birthday template has none).</summary>
    public Holiday? Holiday { get; init; }

    /// <summary>True for a template the user saved (and can delete).</summary>
    public bool IsUser => FilePath is not null;

    /// <summary>True for the blank label.</summary>
    public bool IsBlank => Document is null;

    /// <summary>
    /// The label to put in the window. A built-in template takes the window's label size; a user's keeps its own.
    /// Null for the blank label: the window then clears the text and keeps everything else.
    /// </summary>
    public LabelDocument? DocumentFor(string labelSize, decimal widthMm, decimal heightMm) =>
        Document is null ? null
        : IsUser ? Document
        : Document.AutoArrange ? (Document with { LabelSize = labelSize, WidthMm = widthMm, HeightMm = heightMm }).Arranged()
        : Stretched(Document, widthMm, heightMm) with { LabelSize = labelSize };

    /// <summary>
    /// A designed template (its elements placed by hand on its own label) on a label of another size: every
    /// box stretched in step with the label, so the design keeps its look. Texts fit their new boxes, and
    /// pictures keep their proportions inside theirs.
    /// </summary>
    private static LabelDocument Stretched(LabelDocument d, decimal widthMm, decimal heightMm)
    {
        float sx = (float)(widthMm / d.WidthMm), sy = (float)(heightMm / d.HeightMm);
        var elements = d.Elements.Select(e =>
            e.Placed(new RectangleF(e.Bounds.X * sx, e.Bounds.Y * sy, e.Bounds.Width * sx, e.Bounds.Height * sy), (float)e.Rotation));
        return d with { WidthMm = widthMm, HeightMm = heightMm, Elements = new ElementList(elements) };
    }

    /// <summary>The group's name in the app's language.</summary>
    public static string CategoryName(TemplateCategory category) => category switch
    {
        TemplateCategory.Holidays => Strings.TplCatHolidays,
        TemplateCategory.Home => Strings.TplCatHome,
        TemplateCategory.Kitchen => Strings.TplCatKitchen,
        TemplateCategory.Office => Strings.TplCatOffice,
        TemplateCategory.Storage => Strings.TplCatStorage,
        TemplateCategory.Shop => Strings.TplCatShop,
        TemplateCategory.Mine => Strings.TplCatMine,
        _ => "",
    };
}
