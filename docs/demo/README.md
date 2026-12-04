[← Back to the README](../../README.md)

# Demo labels

The labels in the documentation's screenshots, ready to open: download this folder and open a `.label` file in
Label Printer (File › Open, or drag it onto the window). All six are 40 mm wide, for the 40 mm rolls the M110 is
usually sold with. The companies, people and products on them are made up.

| Label | Size | What it shows |
|---|---|---|
| [Product label](Product%20label.label) | 40 × 30 mm | Filled in from [`products.csv`](products.csv): product, best-before date, price and size in a white-on-black box, an EAN-13 barcode; copies per row from the list's *Copies* column |
| [Shipping label](Shipping%20label.label) | 40 × 60 mm | Sender, a large address, a tracking QR code, the order number and parcel details, separated by lines in a rounded frame |
| [Asset tag](Asset%20tag.label) | 40 × 20 mm | A white-on-black owner band and a Code 128 barcode numbered with `{counter:000000}`, starting at 142 |
| [Freezer label](Freezer%20label.label) | 40 × 30 mm | The snowflake motif, the dish, and the dates frozen and use-by: `{date:yyyy-MM-dd}` and `{date+3m:yyyy-MM-dd}` |
| [Guest Wi-Fi](Guest%20Wi-Fi.label) | 40 × 30 mm | A Wi-Fi QR code that phones scan to join, with the network name and password beside it |
| [Name badge](Name%20badge.label) | 40 × 30 mm | An event band, the name in large type, the role, and the place and date between two star motifs |

<p>
  <img src="../images/main-shipping.png" alt="The shipping label" width="49%">
  <img src="../images/main-badge.png" alt="The name badge" width="49%">
</p>

## Making them again

The labels are written by `DemoLabels.cs` (debug builds only) and the screenshots by
[`tools/docs-screenshots.ps1`](../../tools/docs-screenshots.ps1). See [Development](../development.md#screenshots).
