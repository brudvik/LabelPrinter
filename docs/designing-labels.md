[← Back to the README](../README.md)

# Designing labels

A label is a stack of **layers**. Each layer is a text, a code, a picture or a shape in a box of its own, which
you move, size and turn on the label. The window has three parts: the **ribbon** at the top, the **cards** on
the left for the selected layer, and the **label** itself in the middle, drawn as a die-cut label at its real
proportions.

![The main window: the ribbon, the cards on the left, the label with its rulers, and six labels in tabs](images/main-hero.png)

## Tabs

Every label opens in a tab of its own, so a product label, a shipping label and a name badge can be open at the
same time. Each tab keeps its own label, file, list and undo history. The tabs that were open when you closed
the app are opened again the next time you start it, unsaved changes included. They are also kept every half minute
while you work, so the labels come back after a crash or a power cut. **Ctrl+N** starts a new label
from a [template](templates-and-motifs.md), **Ctrl+W** closes the current tab, and **+** at the end of the tab
row opens an empty one.

## Layers

The **Layers** card lists everything on the label, top layer first, with an eye to hide a layer without
deleting it. Click a layer in the list or on the label to select it; **Ctrl+click** (or Shift+click), or drag a frame
around them, to select several at once.

![A shipping label built from twelve layers: a frame, lines, texts and a QR code](images/main-shipping.png)

On the label, a selected layer has handles to **size** it and a round handle to **turn** it. The arrow keys move
it half a millimetre at a time (Shift: 5 mm; with the grid on, a grid step), and it snaps to the other layers' edges and centres while you drag.
Layers can be **locked** so they stay put, and **grouped** so they move and size as one.

## The cards

The cards on the left follow the selected layer, and fold away when there is nothing to show:

| Card | What it does |
|---|---|
| **Text** | The text, with variables. Font, size, bold, italic and underline, line and letter spacing, and alignment are on the ribbon's **Home** tab and the **Text Format** tab that appears for a selected text. A text can fit its box automatically or keep its size, and can be printed white on black. |
| **Code** | A QR code, Code 128 or EAN-13 barcode, or a Wi-Fi network, with its contents. See [Barcodes and QR codes](codes.md). |
| **Picture** | A picture or motif: choose, crop, remove the background, brightness, and dots (for photos) or clean black and white (for logos). |
| **Shape** | Lines, rectangles, ellipses, triangles, diamonds, stars and arrows: stroke, fill, patterns, rounded corners, dashes and arrowheads. |

![A freezer label with the snowflake motif selected and the Picture card open](images/main-pictures.png)

## The ribbon

| Tab | What is on it |
|---|---|
| **Home** | Print, print from a list, copies; clipboard; undo and redo; font and alignment; duplicate, delete, select all |
| **Insert** | Text, code, picture, motif; line, frame, ellipse and more shapes; variables |
| **Design** | The label size and margin, border, white on black, turned 90°; order, group, align and turn layers; arrange automatically |
| **Printer** | Which printer, Bluetooth, printer settings; print, preview, print again, calibration; the counter's first number |
| **Jobs** | The job list and the settings for printing from other programs (see [Automation](automation.md)) |
| **View** | Zoom; rulers, snap to grid, the printer's dots; language and light or dark mode; about |

![The Insert tab](images/main-inserttab.png)

![The Design tab](images/main-designtab.png)

Press **Alt** to see a key for every tab and command, so the ribbon can be used without a mouse:

![Key tips shown on the ribbon after pressing Alt](images/main-keytips.png)

## Variables

Texts and codes can hold variables in braces, which are filled in when the label prints:

| Variable | Prints |
|---|---|
| `{date}` | Today's date, e.g. 04.12.2026 |
| `{date+14}`, `{date-1}` | A date this many days from today |
| `{date+2w}`, `{date+1m}`, `{date+1y}` | Weeks, months or years from today |
| `{date:yyyy-MM-dd}` | A date in any .NET date format |
| `{week}`, `{week+1}` | The ISO week number, also with an offset |
| `{time}` | The time, e.g. 14:05 (also takes a format) |
| `{counter}`, `{counter:000000}` | A number that goes up by one for each copy, in any .NET number format |
| `{Product}`, `{Price}` … | A column of the [list](lists.md) being printed |
| `{{` and `}}` | A literal `{` or `}` |

The [freezer label](demo/README.md) prints the day it was frozen and a use-by date three months later with
`{date:yyyy-MM-dd}` and `{date+3m:yyyy-MM-dd}`. The asset tag numbers each copy with `{counter:000000}`.

## Undo, files and the clipboard

- **Undo and redo** (Ctrl+Z / Ctrl+Y) cover every change; typing is undone a word at a time.
- Labels are saved as `.label` files: readable JSON with each layer's box in millimetres. Pictures are stored
  inside the file, so a label can be moved or sent on its own. Files can be dragged onto the window.
- **Paste** takes pictures and text from other programs as new layers.
- **File › Export** saves the label as a PNG picture or a PDF.

![The File menu](images/menu0.png)

## Light and dark, larger text

The app follows Windows' light or dark mode and accent colour, and can be set to either on the **View** tab.
It also follows Windows' text size setting (Accessibility › Text size): the ribbon, cards and dialogs grow with
the text.

![The View tab: zoom, rulers, grid and printer dots, language and theme, about](images/main-viewtab.png)

![The same window in light mode](images/light-main-hero.png)

![About Label Printer](images/about.png)
