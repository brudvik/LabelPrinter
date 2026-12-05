# Label Printer – working rules

A .NET 10 Windows Forms app for Phomemo M110 label printers. The user interface is in Norwegian
and English. Code, names and comments are in English.

## Small files, in ordered folders (enforced by `CodebaseRulesTests`)

- **No source file over 300 lines** (C# and Python, in `src`, `tests` and `tools`). When a file nears the
  limit, split it by area before adding more: a `partial` class over several files named
  `Class.Area.cs` (as `MainWindow/MainForm.*.cs`), or a class of its own. Never raise the limit to fit a file.
- **Every C# file starts its type with an XML `<summary>`** saying what it is for; a partial file says
  which part of the class it holds. Public and internal members get XML docs; comments explain *why*.
- **Code lives in area folders** under `src/LabelPrinter`; only `Program.cs`, `AppSettings.cs` and
  `Localization.cs` stay at the top:

  | Folder | What goes there |
  |---|---|
  | `MainWindow/` | The main window, one partial file per area (menu, toolbars, cards, preview, printing …) |
  | `Controls/` | Reusable controls drawn in the app's style (cards, buttons, drop-downs, status pill) |
  | `Dialogs/` | Dialog windows, all based on `AppDialog` |
  | `Theming/` | Colours, fonts, icons, the toolbar/menu renderer, the window frame |
  | `Labels/` | The label: document and its elements, the app's layout, variables, rendering, codes, pictures, undo |
  | `Canvas/` | Working on the label in the preview: what a click touches, moving, sizing, lining up (no UI code) |
  | `Printing/` | Talking to printers: USB, Bluetooth, Windows driver, status, print runs |
  | `Automation/` | Printing for other programs: the job list, watched folder, command line, web address (HTTP), tray |
  | `Updating/` | Installing and updating with Velopack, and the .label file type |

  A new area gets a new folder (and a line in this table and in `CodebaseRulesTests`).
- **Tests mirror the folders** (`tests/LabelPrinter.Tests/Labels/…`).
- **One namespace, `LabelPrinter`**, for the whole app (one small assembly; per-folder namespaces would
  add usings without adding meaning).

## Working

- Commit after each step, with a message that says what and why.
- Build: `dotnet build`. Tests: `dotnet test --solution LabelPrinter.slnx`. Stop a running
  `LabelPrinter.exe` before building, or the build cannot replace it.
- UI text goes in both `Resources/Strings.resx` (English) and `Strings.nb.resx` (Norwegian).
- Check the look in light and dark mode and with larger text (`LABELPRINTER_TEXT_SCALE=1.5`); debug builds
  can draw themselves to PNG files (see `MainWindow/MainForm.Snapshots.cs`). What snapshots cannot show
  (tabs, closing with unsaved work, crash recovery) is tested by driving the real app with `tools/drive-app.ps1`.
- Never print physical labels while testing: the user tests printing.
