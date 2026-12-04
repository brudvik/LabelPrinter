[← Back to the README](../README.md)

# Barcodes and QR codes

Insert a code with **Insert › Code**, then pick its kind and contents on the **Code** card. A code can hold
[variables](designing-labels.md#variables), so it can number each copy or take its contents from a list.

| Kind | Holds | Typical use |
|---|---|---|
| **QR code** | Any text, e.g. a web address | Tracking links, menus, manuals; phones read it with the camera |
| **Code 128** | Letters, digits and signs | Asset numbers, order numbers, shelf locations |
| **EAN-13** | 12 digits (the 13th, the check digit, is worked out) | Products in shops |
| **Wi-Fi network** | A network name, password and security | Guests scan it to join, without typing |

## Sharp, scannable codes

A code is drawn with every bar and square a whole number of printer dots wide (the M110 prints 8 dots per
millimetre), with a white quiet zone around it. Codes therefore come out sharp and scan reliably, even small
ones. If a code does not fit its box at that size, the card says so instead of printing something no scanner
can read: make the box or the label larger, or put less in the code.

![An asset tag: a Code 128 barcode with an asset number that counts up for each copy](images/main-codes.png)

The asset tag above prints `{counter:000000}` as a Code 128 barcode with the number below it: printing 25 copies
gives 25 tags numbered one after another. **Printer › From no.** sets the first number, and the label remembers
where it got to.

## Wi-Fi QR codes

Choose **Wi-Fi network** as the code's kind, and the card asks for the network's name, password and security,
and whether the network is hidden. The app writes them in the format phone cameras (iPhone and Android)
understand, special characters included.

![A guest Wi-Fi card: the QR code on the left, the network and password on the right](images/main-wifi.png)

## From a list

With a [list](lists.md) open, a code's contents can be a column, such as `{EAN}` on the product label: each row
prints its own barcode.

![A product label with an EAN-13 barcode taken from a list](images/main-hero.png)
