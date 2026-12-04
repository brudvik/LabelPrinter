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
        return
        [
            new("builtin:blank", Strings.TplBlank, TemplateCategory.None, Strings.TplBlankDesc, null),

            .. HolidayTemplates(),

            new("builtin:address", Strings.TplAddress, TemplateCategory.Home, Strings.TplAddressDesc,
                Label(Strings.TplAddressText, bold: false, hAlign: 0)),
            new("builtin:wifi", Strings.TplWifi, TemplateCategory.Home, Strings.TplWifiDesc,
                Label(Strings.TplWifiText, code: new CodeElement { CodeType = CodeType.QrCode, Data = Strings.TplWifiCode })),

            new("builtin:freezer", Strings.TplFreezer, TemplateCategory.Kitchen, Strings.TplFreezerDesc,
                Label(Strings.TplFreezerText, border: true)),
            new("builtin:jar", Strings.TplJar, TemplateCategory.Kitchen, Strings.TplJarDesc,
                PlaceCard(Strings.TplJarText)),

            new("builtin:folder", Strings.TplFolder, TemplateCategory.Office, Strings.TplFolderDesc,
                Label(Strings.TplFolderText)),
            new("builtin:asset", Strings.TplAsset, TemplateCategory.Office, Strings.TplAssetDesc,
                Label(Strings.TplAssetText, code: new CodeElement { CodeType = CodeType.Code128, Data = "INV-{counter:0000}" })),

            new("builtin:shelf", Strings.TplShelf, TemplateCategory.Storage, Strings.TplShelfDesc,
                Label(Strings.TplShelfText)),
            new("builtin:box", Strings.TplBox, TemplateCategory.Storage, Strings.TplBoxDesc,
                Design(Edge(1, 0.8m), Text(Strings.TplBoxText, 3.5f, 3.5f, 33, 23))),

            new("builtin:price", Strings.TplPrice, TemplateCategory.Shop, Strings.TplPriceDesc,
                Label(Strings.TplPriceText)),
            new("builtin:product", Strings.TplProduct, TemplateCategory.Shop, Strings.TplProductDesc,
                Label(Strings.TplProductText, code: new CodeElement { CodeType = CodeType.Ean13, Data = SampleEan })),
            new("builtin:list", Strings.TplList, TemplateCategory.Shop, Strings.TplListDesc,
                Label(Strings.TplListText)),
        ];
    }

    /// <summary>
    /// A template's label: one text (Arial, as large as fits, centred unless told otherwise), maybe a code
    /// and a picture, placed by the app. Starts from the defaults of a new label.
    /// </summary>
    private static LabelDocument Label(string text, bool bold = true, int hAlign = 1, bool border = false,
        CodeElement? code = null, PictureElement? picture = null, int counterNext = 1) =>
        new LabelDocument { Border = border, CounterNext = counterNext }
            .WithMain(new TextElement { Text = Lines(text), Bold = bold, HAlign = hAlign }, code, picture);

    /// <summary>Line breaks as a label stores them (the text files may hold Windows line breaks).</summary>
    private static string Lines(string text) => LabelDocument.NormalizeText(text);
}
