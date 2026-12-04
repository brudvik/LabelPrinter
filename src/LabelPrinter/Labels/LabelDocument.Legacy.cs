using System.Text.Json.Serialization;

namespace LabelPrinter;

/// <summary>
/// The part of the document that reads labels saved before format 2 (in .label files and in the settings'
/// last session): those held one text, one code and one picture as plain fields. They are read here and
/// turned into elements, laid out by the app as before; they are never written again.
/// </summary>
public sealed partial record LabelDocument : IJsonOnDeserialized
{
    // Format 1's fields, read only. Null unless the file had them; cleared once turned into elements, so two
    // documents still compare by their elements alone.
    [JsonInclude, JsonPropertyName("Text"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    private string? _v1Text;
    [JsonInclude, JsonPropertyName("FontFamily"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    private string? _v1FontFamily;
    [JsonInclude, JsonPropertyName("FontSizePt"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    private decimal? _v1FontSizePt;
    [JsonInclude, JsonPropertyName("AutoFit"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    private bool? _v1AutoFit;
    [JsonInclude, JsonPropertyName("Bold"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    private bool? _v1Bold;
    [JsonInclude, JsonPropertyName("HAlign"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    private int? _v1HAlign;
    [JsonInclude, JsonPropertyName("VAlign"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    private int? _v1VAlign;
    [JsonInclude, JsonPropertyName("CodeType"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(JsonStringEnumConverter<CodeType>))]
    private CodeType? _v1CodeType;
    [JsonInclude, JsonPropertyName("CodeData"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    private string? _v1CodeData;
    [JsonInclude, JsonPropertyName("Picture"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    private string? _v1Picture;
    [JsonInclude, JsonPropertyName("PictureDither"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    private bool? _v1PictureDither;

    /// <summary>
    /// After reading: a label from format 1 gets its text, code and picture as elements, placed by the app.
    /// Every text's line breaks are made plain (a file edited by hand may have Windows line breaks).
    /// </summary>
    void IJsonOnDeserialized.OnDeserialized()
    {
        if (FormatVersion < 2 || _v1Text is not null || _v1CodeType is not null || _v1Picture is not null)
        {
            var text = new TextElement
            {
                Text = _v1Text ?? "",
                FontFamily = _v1FontFamily ?? "Arial",
                FontSizePt = _v1FontSizePt ?? 14,
                AutoFit = _v1AutoFit ?? true,
                Bold = _v1Bold ?? true,
                HAlign = _v1HAlign ?? 1,
                VAlign = _v1VAlign ?? 1,
            };
            var code = _v1CodeType is CodeType type && type != CodeType.None ? new CodeElement { CodeType = type, Data = _v1CodeData ?? "" } : null;
            var picture = _v1Picture is string data ? new PictureElement { Picture = data, Dither = _v1PictureDither ?? true } : null;
            _elements = new ElementList(new LabelElement?[] { code, picture, text }.OfType<LabelElement>());
            _v1Text = _v1FontFamily = _v1CodeData = _v1Picture = null;
            _v1FontSizePt = null;
            _v1AutoFit = _v1Bold = _v1PictureDither = null;
            _v1HAlign = _v1VAlign = null;
            _v1CodeType = null;
        }
        _elements = new ElementList(_elements.Select(e => e is TextElement t ? t with { Text = NormalizeText(t.Text) } : e));
        _formatVersion = CurrentFormatVersion; // read into today's format: compares equal to the same label made now
    }
}
