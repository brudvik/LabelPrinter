using System.Text.Json;
using System.Text.Json.Serialization;

namespace LabelPrinter;

/// <summary>One cell of a list changed in the app: the row (0-based, as read from the file), the column and the new value.</summary>
public sealed record DataEdit(int Row, string Column, string Value);

/// <summary>
/// Cells of a list changed in the app before printing (a price corrected, a name shortened), kept with the
/// label rather than written to the list's file, which may be an Excel workbook or belong to someone else.
/// Laid over the file each time it is read, so the file can still change under them. Two sets are equal when
/// they hold the same changes, so a label compares equal to its saved file (for unsaved changes and undo).
/// </summary>
[JsonConverter(typeof(DataEditsConverter))]
public sealed class DataEdits : IReadOnlyList<DataEdit>, IEquatable<DataEdits>
{
    private readonly DataEdit[] _items;

    /// <summary>The changes, one per cell (a later change to a cell replaces an earlier), in row and column order.</summary>
    public DataEdits(IEnumerable<DataEdit> edits) =>
        _items = [.. edits.GroupBy(e => (e.Row, Column: e.Column.ToUpperInvariant())).Select(g => g.Last())
            .OrderBy(e => e.Row).ThenBy(e => e.Column, StringComparer.OrdinalIgnoreCase)];

    public int Count => _items.Length;
    public DataEdit this[int index] => _items[index];
    public IEnumerator<DataEdit> GetEnumerator() => ((IEnumerable<DataEdit>)_items).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _items.GetEnumerator();

    /// <summary>The changed value of a cell, or null if it is as in the file.</summary>
    public string? ValueOf(int row, string column) =>
        _items.FirstOrDefault(e => e.Row == row && e.Column.Equals(column, StringComparison.OrdinalIgnoreCase))?.Value;

    public bool Equals(DataEdits? other) => other is not null && _items.AsSpan().SequenceEqual(other._items);
    public override bool Equals(object? obj) => Equals(obj as DataEdits);
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var item in _items) hash.Add(item);
        return hash.ToHashCode();
    }

    /// <summary>Written and read as a plain JSON array of { Row, Column, Value }.</summary>
    private sealed class DataEditsConverter : JsonConverter<DataEdits>
    {
        public override DataEdits Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new(JsonSerializer.Deserialize<DataEdit[]>(ref reader, options) ?? []);

        public override void Write(Utf8JsonWriter writer, DataEdits value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, value._items, options);
    }
}
