# Changelog

All notable changes to Label Printer are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- A setup program, `LabelPrinter-win-Setup.exe`: installs for the Windows user without administrator rights,
  with a Start menu shortcut, and uninstalls from Windows' settings.
- Automatic updates: the app looks for a new version at start, downloads it in the background and installs it
  when it closes, or at once from **View › Updates › Restart and update**. Looking at start can be turned off
  in the same menu.
- `.label` files open in Label Printer when double-clicked (set up by the setup program).

### Changed

- Releases come as a setup program and a portable zip instead of a zip with one exe. The app is now a folder
  of files rather than one large exe, so it starts faster and updates download only what changed. Copies
  from the 1.0 zips do not update themselves: install with the setup program once.

## [1.0.1] - 2026-12-05

### Added

- Label Printer is now licensed under the MIT License (`LICENSE`), and every third-party licence (Fluent
  UI System Icons, Fluent Emoji, ZXing.Net, .NET) is in `THIRD-PARTY-NOTICES.txt`; both come with the app.
- The About box names the licence and every third-party part with its licence.

## [1.0.0] - 2026-12-04

### Added

- Printing on Phomemo M110 / M110S label printers (also sold by Clas Ohlson as BT-M110) directly over USB
  or Bluetooth without a driver, or through a Windows printer; pairing Bluetooth printers from the app.
- Live printer status: on or off, battery, labels loaded, lid open, firmware.
- Labels built from layers: texts, QR codes, Code 128 and EAN-13 barcodes, pictures, motifs, lines and
  shapes (frame, ellipse, triangle, diamond, star, arrow), each moved, sized and turned freely on the label.
- Layers panel: show, hide, lock, order and group layers; choosing several at once; changing several
  texts or shapes at once.
- Several labels open at once in tabs, restored at the next start with unsaved changes, and kept every
  half minute so work survives a crash.
- An Office-style ribbon with key tips (Alt), a contextual Format tab with position and size in mm,
  rulers, snapping, equal spacing and measurements while dragging.
- Text formatting: any installed font, bold, italic, underline, line and letter spacing, alignment,
  automatic sizing, white on black; typing a text right on the label.
- Wi-Fi QR codes filled in as a form.
- Variables: dates and dates ahead (days, weeks, months, years), the week number, the time, and a
  counter that numbers each copy.
- Printing from CSV lists and Excel workbooks, one label per row; a list window to tick rows, correct
  cells, build and save lists, and take copies from a column.
- Templates for every new label, holiday and party templates with the coming holiday first, 32 motifs,
  and templates of your own.
- Pictures printed as dots (dithering) or clean black and white, with brightness, crop and remove
  background.
- Print preview in printer dots, print darkness, printer models and label sizes of your own, print
  calibration, and printing the last job again.
- Undo and redo for every change; copy, cut and paste, also of pictures and text from other programs.
- Save and open `.label` files; export to PNG and PDF; one app at a time, later starts open their file
  in a tab.
- Automation: a job list fed by a watched folder, the command line and a local HTTP API (off until
  turned on, with a key), running beside the clock if wanted.
- Light and dark mode, Windows' accent colour and text size, and an English and Norwegian user interface.
- Documentation with screenshots, a demo label set, and a release script.
- The About box names the author, with an e-mail address.

[Unreleased]: https://github.com/brudvik/LabelPrinter/compare/v1.0.1...HEAD
[1.0.1]: https://github.com/brudvik/LabelPrinter/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/brudvik/LabelPrinter/releases/tag/v1.0.0
