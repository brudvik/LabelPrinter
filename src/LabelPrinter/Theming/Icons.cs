using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace LabelPrinter;

/// <summary>An icon in the Fluent UI System Icons fonts: its code point in the regular and in the filled font.</summary>
public readonly record struct IconGlyph(int Regular, int Filled);

/// <summary>
/// Toolbar, menu and status icons, drawn at run time from Microsoft's Fluent UI System Icons
/// (MIT licence, https://github.com/microsoft/fluentui-system-icons) so they stay sharp at any display scaling.
/// <para>
/// The two fonts in Resources/Fonts hold only the icons listed here (made with fontTools' pyftsubset from the
/// published fonts), about 15 kB each instead of 3 MB. Being part of the app, the icons look the same on
/// Windows 10 and 11. They are single-colour shapes, painted in the theme's text colour (or another colour
/// given), so they suit light and dark mode alike. Each icon has a regular (outline) and a filled form; the
/// filled one marks a toggle that is on.
/// </para>
/// <para>To add an icon: add its name to tools/subset-icons.py, run it (it rebuilds both fonts) and paste
/// the line it prints below.</para>
/// </summary>
public sealed class Icons
{
    public static readonly IconGlyph Print = new(0xF62A, 0xF634); // print
    public static readonly IconGlyph Preview = new(0xE5F2, 0xE5FF); // eye
    public static readonly IconGlyph NewDoc = new(0xE4DB, 0xE4E7); // document_add
    public static readonly IconGlyph Open = new(0xF42E, 0xF432); // folder_open
    public static readonly IconGlyph Save = new(0xF67F, 0xF689); // save
    public static readonly IconGlyph SaveAs = new(0xEA48, 0xEA50); // save_edit
    public static readonly IconGlyph Undo = new(0xF199, 0xF199); // arrow_undo
    public static readonly IconGlyph Redo = new(0xF16E, 0xF16E); // arrow_redo
    public static readonly IconGlyph Bluetooth = new(0xF1DE, 0xF1DE); // bluetooth
    public static readonly IconGlyph Usb = new(0xF83F, 0xF857); // usb_stick
    public static readonly IconGlyph Ruler = new(0xF67C, 0xF686); // ruler
    public static readonly IconGlyph Bold = new(0xF7A4, 0xF7BC); // text_bold
    public static readonly IconGlyph Italic = new(0xF7F4, 0xF80C); // text_italic
    public static readonly IconGlyph Crop = new(0xE42B, 0xE437); // crop
    public static readonly IconGlyph Eraser = new(0xE5E4, 0xE5F1); // eraser
    public static readonly IconGlyph Underline = new(0xF80A, 0xF823); // text_underline
    public static readonly IconGlyph LineSpacing = new(0xF7F6, 0xF80E); // text_line_spacing
    public static readonly IconGlyph LetterSpacing = new(0xE07D, 0xE07D); // arrow_autofit_width_dotted
    public static readonly IconGlyph FontGlyph = new(0xF7E4, 0xF7FC); // text_font
    public static readonly IconGlyph FitToBox = new(0xE139, 0xE13D); // auto_fit_width
    public static readonly IconGlyph AlignLeft = new(0xF79F, 0xF7B7); // text_align_left
    public static readonly IconGlyph AlignCenter = new(0xF799, 0xF7B1); // text_align_center
    public static readonly IconGlyph AlignRight = new(0xF7A1, 0xF7B9); // text_align_right
    public static readonly IconGlyph AlignTop = new(0xE04A, 0xE04A); // align_top
    public static readonly IconGlyph AlignMiddle = new(0xE02B, 0xE02B); // align_center_vertical
    public static readonly IconGlyph AlignBottom = new(0xE01F, 0xE01F); // align_bottom
    public static readonly IconGlyph Square = new(0xE19C, 0xE1B0); // border_all
    public static readonly IconGlyph Rotate = new(0xF185, 0xF185); // arrow_rotate_clockwise
    public static readonly IconGlyph Invert = new(0xE452, 0xE45E); // dark_theme
    public static readonly IconGlyph Grid = new(0xE6C4, 0xE6D1); // grid_dots
    public static readonly IconGlyph Refresh = new(0xF190, 0xF190); // arrow_sync
    public static readonly IconGlyph Info = new(0xF4A3, 0xF4AA); // info
    public static readonly IconGlyph Exit = new(0xE0C4, 0xE0C4); // arrow_exit
    public static readonly IconGlyph History = new(0xF47E, 0xF485); // history
    public static readonly IconGlyph ChevronLeft = new(0xF2AA, 0xF2AA); // chevron_left
    public static readonly IconGlyph ChevronRight = new(0xF2B0, 0xF2B0); // chevron_right
    public static readonly IconGlyph ChevronDown = new(0xF2A3, 0xF2A3); // chevron_down
    public static readonly IconGlyph ChevronUp = new(0xF2B6, 0xF2B6); // chevron_up
    public static readonly IconGlyph Clear = new(0xF369, 0xF369); // dismiss
    public static readonly IconGlyph Braces = new(0xE1D5, 0xE1E9); // braces
    public static readonly IconGlyph Settings = new(0xF6A9, 0xF6B2); // settings
    public static readonly IconGlyph Options = new(0xF587, 0xF591); // options
    public static readonly IconGlyph TextSection = new(0xED63, 0xED63); // text_t
    public static readonly IconGlyph QrCode = new(0xE9EC, 0xE9F4); // qr_code
    public static readonly IconGlyph Image = new(0xF488, 0xF48F); // image
    public static readonly IconGlyph ImageAdd = new(0xE71A, 0xE727); // image_add
    public static readonly IconGlyph Table = new(0xF75D, 0xF775); // table
    public static readonly IconGlyph DocumentTable = new(0xE54B, 0xE557); // document_table
    public static readonly IconGlyph Delete = new(0xF34C, 0xF34C); // delete
    public static readonly IconGlyph ZoomIn = new(0xF8C4, 0xF8DC); // zoom_in
    public static readonly IconGlyph ZoomOut = new(0xF8C6, 0xF8DE); // zoom_out
    public static readonly IconGlyph ZoomFit = new(0xEE8C, 0xEE8C); // zoom_fit
    public static readonly IconGlyph Language = new(0xF4F3, 0xF4FD); // local_language
    public static readonly IconGlyph Copy = new(0xF32B, 0xF32B); // copy
    public static readonly IconGlyph Number = new(0xF57D, 0xF587); // number_symbol
    public static readonly IconGlyph Checkmark = new(0xF298, 0xF298); // checkmark_circle
    public static readonly IconGlyph Warning = new(0xF869, 0xF881); // warning
    public static readonly IconGlyph ErrorCircle = new(0xF3F1, 0xF3F0); // error_circle
    public static readonly IconGlyph Power = new(0xF60E, 0xF618); // power
    public static readonly IconGlyph Battery0 = new(0xF1BB, 0xF1BB); // battery_0
    public static readonly IconGlyph Battery2 = new(0xF1BF, 0xF1BF); // battery_2
    public static readonly IconGlyph Battery4 = new(0xF1C3, 0xF1C3); // battery_4
    public static readonly IconGlyph Battery6 = new(0xF1C7, 0xF1C7); // battery_6
    public static readonly IconGlyph Battery8 = new(0xF1CB, 0xF1CB); // battery_8
    public static readonly IconGlyph Battery10 = new(0xE143, 0xE14E); // battery_10
    public static readonly IconGlyph BatteryCharge = new(0xF1CF, 0xF1CF); // battery_charge
    public static readonly IconGlyph Plug = new(0xE999, 0xE9AB); // plug_connected
    public static readonly IconGlyph PlugDisconnected = new(0xF609, 0xF613); // plug_disconnected
    public static readonly IconGlyph Calendar = new(0xE24E, 0xE262); // calendar_ltr
    public static readonly IconGlyph Clock = new(0xF2DD, 0xF2DD); // clock
    public static readonly IconGlyph Barcode = new(0xF1BA, 0xF1BA); // barcode_scanner
    public static readonly IconGlyph Help = new(0xF63D, 0xF647); // question_circle
    public static readonly IconGlyph Document = new(0xF378, 0xF378); // document
    public static readonly IconGlyph TextNumber = new(0xF7F9, 0xF812); // text_number_list_ltr
    public static readonly IconGlyph Color = new(0xF2F5, 0xF2F5); // color
    public static readonly IconGlyph Sparkle = new(0xEB33, 0xEB3C); // sparkle
    public static readonly IconGlyph Tag = new(0xF77C, 0xF794); // tag
    public static readonly IconGlyph Search = new(0xF68F, 0xF699); // search
    public static readonly IconGlyph Add = new(0xF109, 0xF109); // add
    public static readonly IconGlyph Line = new(0xF4E0, 0xF4EA); // line_horizontal_1
    public static readonly IconGlyph Rectangle = new(0xEA09, 0xEA11); // rectangle_landscape
    public static readonly IconGlyph Ellipse = new(0xF2BB, 0xF2BB); // circle
    public static readonly IconGlyph Shapes = new(0xF6AD, 0xF6B6); // shapes
    public static readonly IconGlyph EyeOff = new(0xE5F5, 0xE602); // eye_off
    public static readonly IconGlyph Layers = new(0xF4CB, 0xF4D5); // layer
    public static readonly IconGlyph ToFront = new(0xE9AE, 0xE9C0); // position_to_front
    public static readonly IconGlyph Forward = new(0xE9AA, 0xE9BC); // position_forward
    public static readonly IconGlyph Backward = new(0xE9A8, 0xE9BA); // position_backward
    public static readonly IconGlyph ToBack = new(0xE9AC, 0xE9BE); // position_to_back
    public static readonly IconGlyph ObjectLeft = new(0xE033, 0xE033); // align_left
    public static readonly IconGlyph ObjectCenter = new(0xE025, 0xE025); // align_center_horizontal
    public static readonly IconGlyph ObjectRight = new(0xE039, 0xE039); // align_right
    public static readonly IconGlyph DistributeH = new(0xE042, 0xE042); // align_space_evenly_horizontal
    public static readonly IconGlyph DistributeV = new(0xE043, 0xE043); // align_space_evenly_vertical
    public static readonly IconGlyph RotateLeft = new(0xF187, 0xF187); // arrow_rotate_counterclockwise
    public static readonly IconGlyph Cut = new(0xF33A, 0xF33A); // cut
    public static readonly IconGlyph Paste = new(0xF2D5, 0xF2D5); // clipboard_paste
    public static readonly IconGlyph LineDashes = new(0xE769, 0xE777); // line_dashes
    public static readonly IconGlyph LineStyle = new(0xE76E, 0xE77C); // line_style
    public static readonly IconGlyph ArrowRight = new(0xF181, 0xF181); // arrow_right
    public static readonly IconGlyph ArrowLeft = new(0xF15B, 0xF15B); // arrow_left
    public static readonly IconGlyph Resize = new(0xF66C, 0xF676); // resize
    public static readonly IconGlyph LockClosed = new(0xE78F, 0xE79D); // lock_closed
    public static readonly IconGlyph LockOpen = new(0xE795, 0xE7A3); // lock_open
    public static readonly IconGlyph TextOnBlack = new(0xF2F7, 0xF2F7); // color_background
    public static readonly IconGlyph Triangle = new(0xEDA6, 0xEDA6); // triangle
    public static readonly IconGlyph Star = new(0xF70F, 0xF718); // star
    public static readonly IconGlyph Diamond = new(0xE4BB, 0xE4C7); // diamond
    public static readonly IconGlyph FillPattern = new(0xF2F9, 0xF2F9); // color_fill
    public static readonly IconGlyph Reprint = new(0xF171, 0xF171); // arrow_repeat_all
    public static readonly IconGlyph WeekNumber = new(0xE26D, 0xE281); // calendar_week_numbers
    public static readonly IconGlyph ArrowUp = new(0xF19B, 0xF19B); // arrow_up
    public static readonly IconGlyph ArrowDown = new(0xF148, 0xF148); // arrow_down
    public static readonly IconGlyph Sort = new(0xF18A, 0xF18A); // arrow_sort
    public static readonly IconGlyph RowAdd = new(0xEC2A, 0xEC24); // table_insert_row
    public static readonly IconGlyph ColumnAdd = new(0xEC26, 0xEC20); // table_insert_column
    public static readonly IconGlyph RowDelete = new(0xEC10, 0xEC0A); // table_delete_row
    public static readonly IconGlyph ColumnDelete = new(0xEC0C, 0xEC06); // table_delete_column
    public static readonly IconGlyph Rename = new(0xF669, 0xF673); // rename
    public static readonly IconGlyph Jobs = new(0xEC92, 0xEC90); // task_list_ltr
    public static readonly IconGlyph Inbox = new(0xF514, 0xF51E); // mail_inbox
    public static readonly IconGlyph Pause = new(0xF5A1, 0xF5AB); // pause
    public static readonly IconGlyph Play = new(0xF605, 0xF60F); // play
    public static readonly IconGlyph Globe = new(0xF45A, 0xF45E); // globe

    // ---------- the fonts ----------

    private static readonly PrivateFontCollection Fonts = LoadFonts();
    private static readonly FontFamily RegularFamily = Fonts.Families.First(f => f.Name.EndsWith("Regular"));
    private static readonly FontFamily FilledFamily = Fonts.Families.First(f => f.Name.EndsWith("Filled"));

    /// <summary>
    /// Loads the two embedded fonts. GDI+ reads a memory font from the given memory for as long as it is used,
    /// so the memory is allocated once and never freed (the fonts live as long as the app).
    /// </summary>
    private static PrivateFontCollection LoadFonts()
    {
        var fonts = new PrivateFontCollection();
        foreach (string name in new[] { "FluentIcons-Regular.ttf", "FluentIcons-Filled.ttf" })
        {
            using var stream = typeof(Icons).Assembly.GetManifestResourceStream("LabelPrinter.Fonts." + name)
                ?? throw new InvalidOperationException("Missing embedded font " + name);
            byte[] data = new byte[stream.Length];
            stream.ReadExactly(data);
            IntPtr memory = Marshal.AllocCoTaskMem(data.Length);
            Marshal.Copy(data, 0, memory, data.Length);
            fonts.AddMemoryFont(memory, data.Length);
        }
        return fonts;
    }

    // ---------- drawing ----------

    private readonly int _size;
    private readonly Color _ink;

    /// <param name="size">Icon size in pixels (16 at 100 % scaling).</param>
    /// <param name="ink">Default colour; the theme's text colour if not given.</param>
    public Icons(int size, Color? ink = null)
    {
        _size = size;
        _ink = ink ?? Theme.Text;
    }

    /// <summary>The size icons are drawn at, in pixels.</summary>
    public int Size => _size;

    /// <summary>An icon as a bitmap, in the default colour or <paramref name="color"/>; filled if asked.</summary>
    public Bitmap Glyph(IconGlyph glyph, Color? color = null, bool filled = false) =>
        Render(glyph, _size, color ?? _ink, filled);

    /// <summary>
    /// Draws an icon into a square bitmap. The fonts put each icon in the em square, standing on the baseline;
    /// GDI+ puts the top of the line (the font's ascent above the em square) at the origin. So the icon is
    /// drawn as a path with the em size equal to the bitmap and moved up by the gap between ascent and em,
    /// which places the icon's 20 × 20 design grid exactly on the bitmap.
    /// </summary>
    public static Bitmap Render(IconGlyph glyph, int size, Color color, bool filled = false)
    {
        var family = filled ? FilledFamily : RegularFamily;
        int code = filled ? glyph.Filled : glyph.Regular;
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var path = new GraphicsPath();
        float em = family.GetEmHeight(FontStyle.Regular);
        float lift = (family.GetCellAscent(FontStyle.Regular) - em) / em * size;
        path.AddString(char.ConvertFromUtf32(code), family, (int)FontStyle.Regular, size, new PointF(0, -lift),
            StringFormat.GenericTypographic);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
        return bmp;
    }

    /// <summary>The battery icon nearest a charge level in percent (0–100).</summary>
    public static IconGlyph Battery(int percent) => Math.Clamp(percent, 0, 100) switch
    {
        >= 95 => Battery10,
        >= 70 => Battery8,
        >= 50 => Battery6,
        >= 30 => Battery4,
        >= 10 => Battery2,
        _ => Battery0,
    };
}
