<p align="center">
  <img src="docs/images/logo.png" alt="Label Printer" width="112">
</p>

<h1 align="center">Label Printer</h1>

<p align="center">
  <strong>Design and print professional labels on Phomemo M110 thermal printers, with no driver needed.</strong><br>
  Text, barcodes, QR codes, pictures and shapes in layers · print from lists · automation for other programs
</p>

<p align="center">
  <img alt="Windows 10 and 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white">
  <img alt="Windows Forms" src="https://img.shields.io/badge/UI-Windows%20Forms-5C2D91">
  <img alt="Tests: xUnit" src="https://img.shields.io/badge/tests-xUnit-2EA043">
  <img alt="Languages: English and Norwegian" src="https://img.shields.io/badge/languages-English%20%7C%20Norsk-informational">
  <img alt="Printers: Phomemo M110 / M110S" src="https://img.shields.io/badge/printers-Phomemo%20M110%20%2F%20M110S-orange">
</p>

<p align="center"><a href="https://www.brudvik.org/prosjekter/labelprinter?utm_source=github.com">Project page on brudvik.org</a> · <a href="https://www.brudvik.org/artikler/etiketter-uten-driver-phomemo?utm_source=github.com">Article (in Norwegian): how Label Printer talks to the printer</a></p>

<p align="center">
  <img src="docs/images/main-hero.png" alt="The Label Printer main window in dark mode: a product label with a price box and an EAN-13 barcode, filled in from a list, with five more labels open in tabs" width="900">
</p>

## Overview

Label Printer is a Windows desktop app for the **Phomemo M110 / M110S** label printer, also sold by Clas Ohlson as
*Etikettskriver Bluetooth BT-M110*. It talks to the printer directly over **USB** or **Bluetooth** using the
printer's own commands, so there is nothing else to install, and it can also print through the Windows driver.

Labels are built from **layers**: texts, QR codes and barcodes, pictures and motifs, lines and shapes, each in its
own box that you move, size and turn on the label. Several labels stay open side by side in **tabs**, and the
open tabs are restored the next time you start the app. A label can be filled in from a **CSV or Excel list**,
one label per row, and **other programs** can print through a watched folder, the command line or a local web
address, with every job in a job list.

The app follows Windows: light or dark mode, the accent colour, the text size setting, and English or
Norwegian.

## Features

| | |
|---|---|
| 🎨 **[Designing labels](docs/designing-labels.md)** | Tabs, layers, cards for text, codes, pictures and shapes; drag, size, turn, line up, group, lock; undo and redo; variables such as `{date+3m}` and `{counter}` |
| ▦ **[Barcodes and QR codes](docs/codes.md)** | QR codes, Code 128 and EAN-13, sized to whole printer dots so they scan; Wi-Fi QR codes filled in as a form |
| 🖼️ **[Templates and motifs](docs/templates-and-motifs.md)** | Ready-made labels for the kitchen, office, shop, storage and holidays; 32 motifs; your own templates |
| 📋 **[Printing from a list](docs/lists.md)** | One label per row of a CSV or Excel file; pick rows, edit values, copies per row from a column |
| 🖨️ **[Printing](docs/printing.md)** | USB, Bluetooth or a Windows printer; live status (battery, paper, lid); print preview in printer dots; darkness; calibration |
| ⚙️ **[Automation](docs/automation.md)** | A job list fed by a watched folder, the command line and an HTTP API with a key; runs beside the clock |
| 🧪 **[Demo labels](docs/demo/README.md)** | The six labels and the product list in these screenshots, ready to open |
| 🛠️ **[Development](docs/development.md)** | Building, testing, the project's layout and house rules, screenshots, notes on the printer's protocol |

## A closer look

<table>
  <tr>
    <td width="50%"><a href="docs/designing-labels.md"><img src="docs/images/main-shipping.png" alt="A shipping label with a sender, a large address, a QR code and parcel details"></a></td>
    <td width="50%"><a href="docs/codes.md"><img src="docs/images/main-wifi.png" alt="A guest Wi-Fi card with a QR code that phones scan to join"></a></td>
  </tr>
  <tr>
    <td align="center"><sub>Layers on a shipping label</sub></td>
    <td align="center"><sub>A Wi-Fi QR code, filled in as a form</sub></td>
  </tr>
  <tr>
    <td><a href="docs/lists.md"><img src="docs/images/demolist.png" alt="The list window with eight products, one row unticked"></a></td>
    <td><a href="docs/automation.md"><img src="docs/images/jobs.png" alt="The job list with jobs from a folder, the web address and the command line"></a></td>
  </tr>
  <tr>
    <td align="center"><sub>Printing from a list</sub></td>
    <td align="center"><sub>The job list for other programs</sub></td>
  </tr>
</table>

## Getting started

1. Download **`LabelPrinter-win-Setup.exe`** from the [latest release](https://github.com/brudvik/LabelPrinter/releases/latest)
   and run it. It installs for your Windows user only (no administrator rights, no .NET install needed), adds
   Label Printer to the Start menu and the desktop, and makes `.label` files open in it. Windows may warn about
   an unknown publisher, since the setup program is not signed: choose *More info › Run anyway*.
   The app then keeps itself up to date: it looks for a new version at start, downloads it in the background
   and installs it when you close it (or at once from **View › Updates**). Prefer no installation? Use
   `LabelPrinter-win-Portable.zip` from the same release, which updates itself too.
2. Connect the printer with its USB cable, or use the Bluetooth button on the **Printer** tab to pair it from the app.
3. Pick a template with **Ctrl+N**, or open one of the [demo labels](docs/demo/README.md), and press **Print**.

## Supported printers

| Printer | USB id | Status |
|---|---|---|
| Clas Ohlson *Etikettskriver Bluetooth BT-M110* (reports itself as M110S, firmware 2.2.6) | `0483:5740` | Tested: printing, codes, pictures, status |
| Phomemo M110 / M110S | `0493:8760` (reported) or as above | Expected to work: same printer family and commands, not tested |

Direct USB printing looks for the USB ids above. Any of these printers also works through its Windows driver,
chosen in the printer list. Other Phomemo models (M120, M220, M02, T02 …) use different print heads or commands
and are not supported.

## Requirements

- Windows 10 (version 2004 or newer) or Windows 11, 64-bit
- For Bluetooth: Bluetooth on the PC (a desktop PC's built-in Wi-Fi/Bluetooth card needs its antenna attached)
- Nothing else for direct USB printing; to print through Windows instead, the printer's driver
  (the printer then appears as *M110S Printer*)

## Licence

Label Printer is free software under the [MIT License](LICENSE), © 2026 Kjell Arne Brudvik.

It is built with the following, each under its own licence; the full texts are in
[THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt), which also comes with the app:

- Icons: [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) © Microsoft, MIT License
- Motifs: [Fluent Emoji](https://github.com/microsoft/fluentui-emoji) (High Contrast) © Microsoft, MIT License
- QR codes and barcodes: [ZXing.Net](https://github.com/micjahn/ZXing.Net) © Michael Jahn, Apache License 2.0
- Runtime: [.NET](https://github.com/dotnet/runtime) and [Windows Forms](https://github.com/dotnet/winforms)
  © .NET Foundation, MIT License
- Installing and updating: [Velopack](https://github.com/velopack/velopack) © Velopack Ltd, MIT License

This app is not made by, endorsed by or affiliated with Phomemo or Clas Ohlson. Product names are trademarks of
their owners and are used only to say which printers the app works with. The companies, people and products on
the demo labels are made up.
