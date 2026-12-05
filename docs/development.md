[← Back to the README](../README.md)

# Development

Label Printer is a .NET 10 Windows Forms app in one project, with an xUnit test project beside it.

## Build, test and publish

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet build                     # build the app and the tests
dotnet test --solution LabelPrinter.slnx
dotnet run --project src/LabelPrinter

# The app, self-contained (no .NET needed on the target PC), as a folder in publish\win-x64\
dotnet publish src/LabelPrinter -p:PublishProfile=win-x64
```

Close a running `LabelPrinter.exe` before building, or the build cannot replace it. The driver test prints to a
file, not to paper, and is skipped on PCs without the M110S driver.

## Releases

Changes are written down in [`CHANGELOG.md`](../CHANGELOG.md) under **[Unreleased]** as they are made, in the
[Keep a Changelog](https://keepachangelog.com/) format (*Added*, *Changed*, *Fixed*, *Removed* …). A release is
then one command, from a clean, committed working tree:

```powershell
.\tools\release.ps1                  # the first release: 1.0.0, as the project file says
.\tools\release.ps1 -Bump minor      # 1.0.0 -> 1.1.0 (also: major, patch; patch if none is given)
.\tools\release.ps1 -Version 2.0.0   # exactly this version
```

The script runs the tests, writes the version into `LabelPrinter.csproj`, and moves the Unreleased notes under
the new version with today's date. It then publishes the app into `releases\v<version>\app\` and packs it with
[Velopack](https://velopack.io) into `releases\v<version>\`: `LabelPrinter-win-Setup.exe`, a portable zip, the
full update package, a delta package against the last release (fetched from GitHub first) and the update feed
(`releases.win.json`). It commits and tags `v<version>`, pushes the commit and the tag, and uploads it all as the
**GitHub release** of the tag, with the changelog's notes as its text.

Installed copies look at the latest GitHub release for a newer version (`src/LabelPrinter/Updating/AppUpdater.cs`),
so a release is in users' hands as soon as it is published. The Velopack CLI (`vpk`) is a local .NET tool, pinned
in `dotnet-tools.json` to the same version as the Velopack package the app uses: update both together.
`dotnet tool restore` installs it; the script does that itself.

Before it changes anything, it checks that the [GitHub CLI](https://cli.github.com/) (`gh`) is installed and
signed in and that the branch is not behind GitHub. With `-NoPush` it stops after the local commit and tag, and
prints the commands to publish later. Releases older than 30 days (`-KeepDays`) are deleted, but the newest is
always kept. `releases/` is not in Git.

## Project layout

| Path | What |
|---|---|
| `src/LabelPrinter/` | The app; `Program.cs`, settings and localization at the top |
| `src/LabelPrinter/MainWindow/` | The main window, a partial class with one file per area (menu, ribbon, cards, preview, printing …) |
| `src/LabelPrinter/Controls/` | Reusable controls drawn in the app's style: cards, buttons, the ribbon, drop-downs, the status pill |
| `src/LabelPrinter/Dialogs/` | Dialog windows, all based on `AppDialog` |
| `src/LabelPrinter/Theming/` | Colours, fonts and text size for light and dark mode, icons, how toolbars and menus are drawn, the window frame |
| `src/LabelPrinter/Labels/` | The label: the document (`.label` files) and its elements, layout, variables, rendering, codes, pictures, templates, undo |
| `src/LabelPrinter/Canvas/` | Working on the label in the preview: what a click touches, moving and sizing, snapping and lining up |
| `src/LabelPrinter/Printing/` | Talking to printers over USB, Bluetooth or a Windows driver; status; print runs |
| `src/LabelPrinter/Automation/` | Printing for other programs: the job list, watched folder, command line, HTTP API, tray |
| `src/LabelPrinter/Updating/` | Installing and updating with [Velopack](https://velopack.io), and the `.label` file type |
| `src/LabelPrinter/Resources/Strings*.resx` | UI text: `Strings.resx` English, `Strings.nb.resx` Norwegian |
| `src/LabelPrinter/Resources/Fonts/` | Icon fonts: [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) © Microsoft, MIT licence, cut down to the icons used |
| `src/LabelPrinter/Resources/Motifs/` | Label motifs: [Fluent Emoji](https://github.com/microsoft/fluentui-emoji) High Contrast © Microsoft, MIT licence, rendered to PNG |
| `tests/LabelPrinter.Tests/` | xUnit tests, in the same folders as the code they test |
| `tools/` | `subset-icons.py` (icon fonts), `build-motifs.py` (motifs, needs `pip install resvg-py`), `drive-app.ps1` (drives the running app), `docs-screenshots.ps1` |
| `docs/` | This documentation, its screenshots and the demo labels |

## House rules

Checked by `CodebaseRulesTests` on every test run (see `CLAUDE.md`):

- **No source file over 300 lines.** A file that grows is split by area (a partial class over several
  `Class.Area.cs` files, or a class of its own), never given an exception.
- **Every C# file documents what it is for** with an XML summary; members have docs, and comments say why.
- **Code lives in the area folders above**, in one namespace, `LabelPrinter`.
- UI text goes in both resource files, English and Norwegian.

To add a language, copy `Strings.nb.resx` to `Strings.<code>.resx`, translate the values, and add the language to
`Localization.Languages`.

## Screenshots

A debug build can draw its own window and dialogs to PNG files, without anyone at the screen. Set
`LABELPRINTER_SNAPSHOT_DIR` to a folder and `LABELPRINTER_SNAPSHOT_STEPS` to steps such as
`main,expand,main2,preview,about`; `LABELPRINTER_TEXT_SCALE=1.5` tries 150 % text and
`LABELPRINTER_SETTINGS_DIR` gives the run a settings folder of its own. The steps are listed in
`MainWindow/MainForm.Snapshots.cs` and `MainForm.SnapshotDemo.cs`.

The documentation's screenshots and demo labels are made by one script:

```powershell
dotnet build
.\tools\docs-screenshots.ps1
```

It writes the [demo labels](demo/README.md), opens them in tabs and draws every part of the app in dark mode
(and the main window in light mode) into `docs/images`. It uses a fresh settings folder of its own, in English,
so your own settings, labels and templates are never read or changed. It never prints: the job list in the
pictures prints to a stand-in that sends nothing.

## Printer notes

Bluetooth, found by testing the same printer: it offers classic Bluetooth with a serial port service (SPP,
RFCOMM) and Bluetooth LE (service `FF00`: write `FF02`, notify `FF03`). LE takes data unpaired but answers only
over a paired, encrypted link, so the app pairs and uses SPP. Over SPP the printer answers status queries and
takes jobs byte for byte as over USB. It calls itself `Q` followed by a serial number.

Found by testing an M110S with firmware 2.2.6:

- Print head: 48 mm, 384 dots at 203 dpi. A 40 mm label sits at about 8.5–48 mm of the head.
- The printer stays visible to Windows when switched off (it charges over USB), but then it does not answer
  status queries. That is how the app tells on from off.
- Status queries (`1F 11 xx`) and replies (`1A xx yy`):

  | Query | Reply | Meaning |
  |---|---|---|
  | `1F 11 08` | `1A 04 nn` | battery, `nn` = percent |
  | `1F 11 11` | `1A 06 89` / `88` | labels loaded / no labels (also while the lid is open) |
  | `1F 11 12` | `1A 05 98` / `99` | lid closed / open |
  | `1F 11 07` | `1A 07 a b c` | firmware version a.b.c |

  `1F 11 0A`, `0B` and `26` **set** the paper type and must not be sent as queries.
