# Label Printer

A Windows app for printing labels on **Phomemo M110 / M110S** thermal label printers over USB or Bluetooth,
including the one Clas Ohlson sells as *Etikettskriver Bluetooth BT-M110*. Norwegian and English user interface.

- Templates for every new label (Ctrl+N): address, Wi-Fi QR code, freezer and jar labels, binder, numbered
  asset tags, shelf and box labels, price labels and barcodes, a label from a list – in Norwegian or English
  with the app; save any label as a template of your own (File → Save as template)
- Holiday and party templates with motifs: gift tags (to/from, or from a list), Christmas, advent calendar
  1–24, Christmas baking, new year, Valentine's day, Easter, 17 May (Norwegian), Halloween, Thanksgiving
  (English), birthday, place cards, wedding, confirmation and christening; the coming holiday's come first
- Text labels with any installed font, automatic sizing, alignment, border, rotation and inversion
- QR codes, Code 128 and EAN-13 barcodes, sized to whole printer dots so they scan; Wi-Fi QR codes filled
  in as a form (network name, password, security) that guests scan to join
- Variables: `{date}`, `{date+14}`, `{date:MMMM yyyy}`, `{time}`, and `{counter}` that numbers each copy
- Print from a CSV list (Excel, Sheets, plain text): one label per row, columns as variables like `{name}`
- 32 motifs for gift tags and holiday labels (gift, Christmas tree, star, heart, pumpkin, rabbit, cake …)
- Logos and pictures, printed as dot patterns for photos (Floyd–Steinberg dithering) or crisp black and white for logos; stored inside the .label file
- Print darkness 1–15 for direct USB printing (6 = normal, as the driver)
- Print preview of every label in a job (each list row and counter value) before printing
- Undo and redo (Ctrl+Z / Ctrl+Y) for every change to the label; typing is undone a word at a time
- Save and open labels as `.label` files (readable JSON: the label's elements – texts, codes, pictures – each
  in a box in mm with its turn), recent files, drag and drop; files from earlier versions open as before
- Preview that matches the printout, with an optional view of the printer's actual dots
- Prints straight over USB or Bluetooth without any driver (the same commands the driver sends), or through a Windows printer
- Bluetooth: find and pair the printer from the app (Windows asks for approval once), then print and see its status without a cable
- Light, dark or as Windows is set, dialogs included; searchable lists (fonts shown in their own typeface)
- A Windows 11 look: Fluent icons, Windows' accent colour, the text column as cards that fold away when not in use,
  a preview with zoom (fit, actual size, Ctrl+wheel) and the label drawn as a die-cut label, a status pill
- Follows Windows' text size setting (Accessibility → Text size): fields, cards and dialogs grow with the text
- Live printer status over USB or Bluetooth: on/off, battery, labels loaded, lid open, firmware
- Labels narrower than the 48 mm print head are placed where the cassette holds them

## Supported printers

| Printer | USB id | Status |
|---|---|---|
| Clas Ohlson *Etikettskriver Bluetooth BT-M110* (reports itself as M110S, firmware 2.2.6) | `0483:5740` | Tested: printing, codes, pictures, status |
| Phomemo M110 / M110S | `0493:8760` (reported) or as above | Expected to work: same printer family and commands, not tested |

Direct USB printing looks for the USB ids above. Any of these printers also works through its Windows driver,
chosen in the printer list. Other Phomemo models (M120, M220, M02, T02 …) use different print heads or
commands and are not supported.

This app is not made by, endorsed by or affiliated with Phomemo or Clas Ohlson.
Product names are trademarks of their owners and are used only to say which printers the app works with.

## Requirements

- Windows 10 (version 2004 or newer) or 11, 64-bit
- For Bluetooth: Bluetooth on the PC. A desktop PC's built-in Wi-Fi/Bluetooth card needs its antenna attached
- Nothing else for direct USB printing; to print through Windows instead, the printer's driver
  (the printer then appears as *M110S Printer*)

## Build, test and publish

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet build                     # build the app and the tests
dotnet test --solution LabelPrinter.slnx
dotnet run --project src/LabelPrinter

# One self-contained exe (no .NET needed on the target PC) in publish\win-x64\
dotnet publish src/LabelPrinter -p:PublishProfile=win-x64
```

The driver test prints to a file, not to paper, and is skipped on PCs without the M110S driver.

## Project layout

| Path | What |
|---|---|
| `src/LabelPrinter/` | The app (Windows Forms); `Program.cs`, settings and localization at the top |
| `src/LabelPrinter/MainWindow/` | The main window, a partial class with one file per area (menu, toolbars, cards, preview, printing …) |
| `src/LabelPrinter/Controls/`, `Dialogs/` | Controls drawn in the app's style; dialog windows |
| `src/LabelPrinter/Theming/` | Colours, fonts and text size for light/dark mode, icons, how toolbars and menus are drawn, the window frame |
| `src/LabelPrinter/Canvas/` | Working on the label in the preview: what a click touches, moving and sizing, lining up |
| `src/LabelPrinter/Labels/` | The label: document (.label files) and its elements, the app's own layout, variables, rendering, QR codes and barcodes, pictures, undo |
| `src/LabelPrinter/Printing/` | Talking to the printer over USB, Bluetooth or a Windows driver; status; print runs |
| `src/LabelPrinter/Resources/Strings*.resx` | UI text: `Strings.resx` English, `Strings.nb.resx` Norwegian |
| `src/LabelPrinter/Resources/Fonts/` | Icon fonts: [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) © Microsoft, MIT licence (see the licence file there), cut down to the icons used |
| `tools/subset-icons.py` | Rebuilds the icon fonts; to add an icon, add its name there |
| `src/LabelPrinter/Resources/Motifs/` | Label motifs (gift, Christmas tree, pumpkin …): [Fluent Emoji](https://github.com/microsoft/fluentui-emoji) High Contrast © Microsoft, MIT licence, rendered to PNG |
| `tools/build-motifs.py` | Rebuilds the motifs (needs `pip install resvg-py`); to add one, add it there and in `Labels/Motifs.cs` |
| `tests/LabelPrinter.Tests/` | xUnit tests, in the same folders as the code they test |

**House rules** (checked by `CodebaseRulesTests` on every test run): no source file over 300 lines –
a file that grows is split by area, not given an exception; every C# file documents what it is for
with an XML summary; code lives in the area folders above. See `CLAUDE.md`.

### Checking the look (debug builds)

A debug build can draw its window and dialogs to PNG files, for checking light/dark mode and large text
without anyone at the screen. Set `LABELPRINTER_SNAPSHOT_DIR` to a folder and `LABELPRINTER_SNAPSHOT_STEPS`
to steps such as `main,expand,main2,preview,about`; `LABELPRINTER_TEXT_SCALE=1.5` tries 150 % text.
The steps are listed in `MainForm.Snapshots.cs`. A snapshot run never changes the saved settings.

To add a language, copy `Strings.nb.resx` to `Strings.<code>.resx`, translate the values,
and add the language to `Localization.Languages`.

## Printer notes

Bluetooth, found by testing the same printer: it offers classic Bluetooth with a serial port service
(SPP, RFCOMM) and Bluetooth LE (service `FF00`: write `FF02`, notify `FF03`). LE takes data unpaired but
answers only over a paired, encrypted link, so the app pairs and uses SPP. Over SPP the printer answers
status queries and takes jobs byte for byte as over USB. It calls itself `Q` followed by a serial number.

Found by testing an M110S with firmware 2.2.6:

- Print head: 48 mm, 384 dots at 203 dpi. A 40 mm label sits at about 8.5–48 mm of the head.
- The printer stays visible to Windows when switched off (it charges over USB), but then it does
  not answer status queries. That is how the app tells on from off.
- Status queries (`1F 11 xx`) and replies (`1A xx yy`):

  | Query | Reply | Meaning |
  |---|---|---|
  | `1F 11 08` | `1A 04 nn` | battery, `nn` = percent |
  | `1F 11 11` | `1A 06 89` / `88` | labels loaded / no labels (also while the lid is open) |
  | `1F 11 12` | `1A 05 98` / `99` | lid closed / open |
  | `1F 11 07` | `1A 07 a b c` | firmware version a.b.c |

  `1F 11 0A`, `0B` and `26` **set** the paper type and must not be sent as queries.
