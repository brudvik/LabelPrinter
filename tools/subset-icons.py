"""
Makes the app's icon fonts: cuts Microsoft's Fluent UI System Icons (MIT licence,
https://github.com/microsoft/fluentui-system-icons) down to the icons the app uses.

Usage (needs Python 3 and fontTools: pip install fonttools):
    1. Download FluentSystemIcons-Regular.ttf/.json and FluentSystemIcons-Filled.ttf/.json from the
       repository's fonts/ folder into a folder.
    2. python tools/subset-icons.py <that folder>
       -> writes src/LabelPrinter/Resources/Fonts/FluentIcons-Regular.ttf and -Filled.ttf and prints the
          IconGlyph lines for src/LabelPrinter/Theming/Icons.cs.

To add an icon: add "FieldName": "icon_name" below (the name as in the .json files, without
"ic_fluent_", size and style), run the script, and paste the printed line into Icons.cs.
"""
import json, os, subprocess, sys

WANT = {
 "Print": "print", "Preview": "eye", "NewDoc": "document_add", "Open": "folder_open", "Save": "save",
 "SaveAs": "save_edit", "Undo": "arrow_undo", "Redo": "arrow_redo", "Bluetooth": "bluetooth", "Usb": "usb_stick",
 "Ruler": "ruler", "Bold": "text_bold", "Italic": "text_italic", "Crop": "crop", "Eraser": "eraser", "Underline": "text_underline",
 "LineSpacing": "text_line_spacing", "LetterSpacing": "arrow_autofit_width_dotted", "FontGlyph": "text_font", "FitToBox": "auto_fit_width",
 "AlignLeft": "text_align_left", "AlignCenter": "text_align_center", "AlignRight": "text_align_right",
 "AlignTop": "align_top", "AlignMiddle": "align_center_vertical", "AlignBottom": "align_bottom",
 "Square": "border_all", "Rotate": "arrow_rotate_clockwise", "Invert": "dark_theme", "Grid": "grid_dots",
 "Refresh": "arrow_sync", "Info": "info", "Exit": "arrow_exit", "History": "history",
 "ChevronLeft": "chevron_left", "ChevronRight": "chevron_right", "ChevronDown": "chevron_down", "ChevronUp": "chevron_up",
 "Clear": "dismiss", "Braces": "braces", "Settings": "settings", "Options": "options",
 "TextSection": "text_t", "QrCode": "qr_code", "Image": "image", "ImageAdd": "image_add", "Table": "table",
 "DocumentTable": "document_table", "Delete": "delete", "ZoomIn": "zoom_in", "ZoomOut": "zoom_out", "ZoomFit": "zoom_fit",
 "Language": "local_language", "Copy": "copy", "Number": "number_symbol",
 "Checkmark": "checkmark_circle", "Warning": "warning", "ErrorCircle": "error_circle", "Power": "power",
 "Battery0": "battery_0", "Battery2": "battery_2", "Battery4": "battery_4", "Battery6": "battery_6", "Battery8": "battery_8",
 "Battery10": "battery_10", "BatteryCharge": "battery_charge", "Plug": "plug_connected", "PlugDisconnected": "plug_disconnected",
 "Calendar": "calendar_ltr", "Clock": "clock", "Barcode": "barcode_scanner", "Help": "question_circle", "Document": "document",
 "TextNumber": "text_number_list_ltr", "Color": "color", "Sparkle": "sparkle", "Tag": "tag", "Search": "search",
 "Add": "add", "Line": "line_horizontal_1", "Rectangle": "rectangle_landscape", "Ellipse": "circle", "Shapes": "shapes",
 "EyeOff": "eye_off", "Layers": "layer", "ToFront": "position_to_front", "Forward": "position_forward",
 "Backward": "position_backward", "ToBack": "position_to_back",
 "ObjectLeft": "align_left", "ObjectCenter": "align_center_horizontal", "ObjectRight": "align_right",
 "DistributeH": "align_space_evenly_horizontal", "DistributeV": "align_space_evenly_vertical",
 "RotateLeft": "arrow_rotate_counterclockwise",
 "Cut": "cut", "Paste": "clipboard_paste", "LineDashes": "line_dashes", "LineStyle": "line_style",
 "ArrowRight": "arrow_right", "ArrowLeft": "arrow_left", "Resize": "resize", "LockClosed": "lock_closed", "LockOpen": "lock_open",
 "TextOnBlack": "color_background", "Triangle": "triangle", "Star": "star", "Diamond": "diamond", "FillPattern": "color_fill",
 "Reprint": "arrow_repeat_all", "WeekNumber": "calendar_week_numbers",
    "ArrowUp": "arrow_up", "ArrowDown": "arrow_down", "Sort": "arrow_sort", "RowAdd": "table_insert_row",
    "ColumnAdd": "table_insert_column", "RowDelete": "table_delete_row", "ColumnDelete": "table_delete_column",
    "Rename": "rename", "Jobs": "task_list_ltr", "Inbox": "mail_inbox", "Pause": "pause", "Play": "play",
    "Globe": "globe",
}

SIZES = (20, 24, 16)   # the 20 px design is preferred; it matches 16-20 px toolbar icons best

def main(folder):
    reg = json.load(open(os.path.join(folder, "FluentSystemIcons-Regular.json")))
    fil = json.load(open(os.path.join(folder, "FluentSystemIcons-Filled.json")))
    picked = []
    for field, base in WANT.items():
        for size in SIZES:
            r = reg.get(f"ic_fluent_{base}_{size}_regular"); f = fil.get(f"ic_fluent_{base}_{size}_filled")
            if r and f:
                picked.append((field, base, r, f)); break
        else:
            sys.exit(f"{field}: no icon named {base!r} in both fonts")
    out = os.path.join(os.path.dirname(__file__), "..", "src", "LabelPrinter", "Resources", "Fonts")
    for style, index in (("Regular", 2), ("Filled", 3)):
        codes = ",".join(sorted({"U+%04X" % p[index] for p in picked}))
        subprocess.check_call([sys.executable, "-m", "fontTools.subset",
            os.path.join(folder, f"FluentSystemIcons-{style}.ttf"), "--unicodes=" + codes,
            "--output-file=" + os.path.join(out, f"FluentIcons-{style}.ttf"), "--no-hinting", "--layout-features="])
    for field, base, r, f in picked:
        print(f"    public static readonly IconGlyph {field} = new(0x{r:X}, 0x{f:X}); // {base}")

if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else ".")
