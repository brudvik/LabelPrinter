using System.Text.Json;

namespace LabelPrinter;

/// <summary>
/// The body of a print request to the web address, read into a <see cref="JobRequest"/>:
/// <c>{"template": "Jam", "rows": [{"Product": "Blueberry", "Price": 45}], "copies": 2}</c>, or
/// <c>"fields": {…}</c> for one label, with Norwegian names too (mal, rader, antall, felt). Values may be text,
/// numbers or true/false; a number is written as it was sent. No network here: tested on its own.
/// </summary>
public static class HttpPrintRequest
{
    /// <summary>The job the body asks for, or null with <paramref name="problem"/> saying what is wrong.</summary>
    public static JobRequest? Parse(string body, string from, out string? problem)
    {
        problem = null;
        try
        {
            using var json = JsonDocument.Parse(body);
            if (json.RootElement.ValueKind != JsonValueKind.Object) return Fail(Strings.HttpNotObject, out problem);
            var root = json.RootElement;
            string? template = Text(Find(root, "template", "mal"));
            if (string.IsNullOrWhiteSpace(template)) return Fail(Strings.HttpNoTemplate, out problem);

            int copies = 1;
            if (Find(root, "copies", "antall") is { } c && !(c.ValueKind == JsonValueKind.Number && c.TryGetInt32(out copies)
                || c.ValueKind == JsonValueKind.String && int.TryParse(c.GetString(), out copies)))
                return Fail(Strings.HttpBadCopies, out problem);

            List<IReadOnlyDictionary<string, string>>? rows = null;
            if (Find(root, "rows", "rader") is { } r)
            {
                if (r.ValueKind != JsonValueKind.Array) return Fail(Strings.HttpBadRows, out problem);
                rows = [];
                foreach (var row in r.EnumerateArray())
                {
                    if (Row(row) is not { } values) return Fail(Strings.HttpBadRows, out problem);
                    rows.Add(values);
                }
            }
            if (Find(root, "fields", "felt") is { } f)
            {
                if (Row(f) is not { } fields) return Fail(Strings.HttpBadRows, out problem);
                // Alone: one label; with rows: the same values on every row.
                if (rows is null) rows = [fields];
                else
                    rows = [.. rows.Select(row =>
                    {
                        var merged = new Dictionary<string, string>(row, StringComparer.OrdinalIgnoreCase);
                        foreach (var (key, value) in fields) merged[key] = value;
                        return (IReadOnlyDictionary<string, string>)merged;
                    })];
            }
            return new JobRequest(template.Trim(), rows, copies, JobSource.Http, from);
        }
        catch (JsonException ex)
        {
            return Fail(string.Format(Strings.HttpBadJson, ex.Message), out problem);
        }
    }

    private static JobRequest? Fail(string message, out string? problem)
    {
        problem = message;
        return null;
    }

    /// <summary>A property by either of its names, case ignored.</summary>
    private static JsonElement? Find(JsonElement obj, params string[] names)
    {
        foreach (var p in obj.EnumerateObject())
            if (names.Any(n => p.Name.Equals(n, StringComparison.OrdinalIgnoreCase))) return p.Value;
        return null;
    }

    /// <summary>A row: an object of names and plain values; null if it is anything else.</summary>
    private static Dictionary<string, string>? Row(JsonElement row)
    {
        if (row.ValueKind != JsonValueKind.Object) return null;
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in row.EnumerateObject())
        {
            if (Text(p.Value) is not { } text) return null;
            values[p.Name] = text;
        }
        return values;
    }

    private static string? Text(JsonElement? value) => value?.ValueKind switch
    {
        JsonValueKind.String => value.Value.GetString(),
        JsonValueKind.Number => value.Value.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null => "",
        _ => null,
    };
}
