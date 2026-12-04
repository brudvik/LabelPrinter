namespace LabelPrinter;

/// <summary>
/// The labels of one print job, variables filled in. When every copy is the same, <paramref name="Scenes"/>
/// holds one label that stands for all of them.
/// </summary>
/// <param name="WidthMm">Label width.</param>
/// <param name="HeightMm">Label height.</param>
/// <param name="Scenes">One per label in print order, or a single one repeated.</param>
/// <param name="Total">How many labels print: the copies of every chosen list row.</param>
/// <param name="ListRows">The list row (0-based) each label comes from, in print order; null without a list.</param>
/// <param name="FirstCounter">The {counter} of the first label.</param>
/// <param name="UsesCounter">Whether the label shows {counter}.</param>
public sealed record PrintRun(float WidthMm, float HeightMm, IReadOnlyList<LabelScene> Scenes, int Total,
    IReadOnlyList<int>? ListRows, int FirstCounter, bool UsesCounter)
{
    /// <summary>Whether the labels come from a list.</summary>
    public bool FromList => ListRows is not null;

    /// <summary>Label <paramref name="index"/> (0-based) as it will print.</summary>
    public LabelScene SceneAt(int index) => Scenes[Scenes.Count == 1 ? 0 : index];

    /// <summary>Draws label <paramref name="index"/> in printer dots, as sent to the printer.</summary>
    public Bitmap Render(int index) => LabelRenderer.Render(SceneAt(index), out _);

    /// <summary>Whether labels differ from one another (a list or a counter), or are all the same.</summary>
    public bool Varies => Scenes.Count > 1;
}
