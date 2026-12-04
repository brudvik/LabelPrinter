namespace LabelPrinter;

/// <summary>
/// The templates that come with the app. Made in code from the UI text each time the picker opens, so the
/// names, descriptions and sample text (a Norwegian or an English address, price or Wi-Fi network) follow
/// the language the app runs in. Each fits any label size, and uses the variables where they help:
/// a freezer label dated today with a use-by date, numbered asset tags, a label filled from a list.
/// </summary>
public sealed partial class TemplateLibrary
{
    /// <summary>A valid EAN-13 (the check digit is right), for the product barcode template.</summary>
    private const string SampleEan = "5901234123457";

    /// <summary>The blank label, then the built-in templates, by group (holidays first; see TemplateLibrary.Holidays.cs).</summary>
    public static IReadOnlyList<LabelTemplate> BuiltIn()
    {
        // Starting point for each: the defaults of a new label (Arial, bold, as large as fits, centred).
        var label = new LabelDocument();
        return
        [
            new("builtin:blank", Strings.TplBlank, TemplateCategory.None, Strings.TplBlankDesc, null),

            .. HolidayTemplates(),

            new("builtin:address", Strings.TplAddress, TemplateCategory.Home, Strings.TplAddressDesc,
                label with { Text = Lines(Strings.TplAddressText), Bold = false, HAlign = 0 }),
            new("builtin:wifi", Strings.TplWifi, TemplateCategory.Home, Strings.TplWifiDesc,
                label with { Text = Lines(Strings.TplWifiText), CodeType = CodeType.QrCode, CodeData = Strings.TplWifiCode }),

            new("builtin:freezer", Strings.TplFreezer, TemplateCategory.Kitchen, Strings.TplFreezerDesc,
                label with { Text = Lines(Strings.TplFreezerText), Border = true }),
            new("builtin:jar", Strings.TplJar, TemplateCategory.Kitchen, Strings.TplJarDesc,
                label with { Text = Lines(Strings.TplJarText) }),

            new("builtin:folder", Strings.TplFolder, TemplateCategory.Office, Strings.TplFolderDesc,
                label with { Text = Lines(Strings.TplFolderText) }),
            new("builtin:asset", Strings.TplAsset, TemplateCategory.Office, Strings.TplAssetDesc,
                label with { Text = Lines(Strings.TplAssetText), CodeType = CodeType.Code128, CodeData = "INV-{counter:0000}" }),

            new("builtin:shelf", Strings.TplShelf, TemplateCategory.Storage, Strings.TplShelfDesc,
                label with { Text = Lines(Strings.TplShelfText) }),
            new("builtin:box", Strings.TplBox, TemplateCategory.Storage, Strings.TplBoxDesc,
                label with { Text = Lines(Strings.TplBoxText), Border = true }),

            new("builtin:price", Strings.TplPrice, TemplateCategory.Shop, Strings.TplPriceDesc,
                label with { Text = Lines(Strings.TplPriceText) }),
            new("builtin:product", Strings.TplProduct, TemplateCategory.Shop, Strings.TplProductDesc,
                label with { Text = Lines(Strings.TplProductText), CodeType = CodeType.Ean13, CodeData = SampleEan }),
            new("builtin:list", Strings.TplList, TemplateCategory.Shop, Strings.TplListDesc,
                label with { Text = Lines(Strings.TplListText) }),
        ];
    }

    /// <summary>Line breaks as a label stores them (the text files may hold Windows line breaks).</summary>
    private static string Lines(string text) => LabelDocument.NormalizeText(text);
}
