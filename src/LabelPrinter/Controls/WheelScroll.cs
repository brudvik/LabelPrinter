using System.Runtime.InteropServices;

namespace LabelPrinter;

/// <summary>
/// Sends the mouse wheel to the scrolling area under the pointer, as Windows 11 does for its own lists.
/// Windows gives the wheel to the control with focus, so turning it over the card column while the canvas
/// had focus zoomed or scrolled the canvas instead. An area registers how it scrolls; a wheel turned over it
/// (or over anything in it, except a number field or drop-down, which use the wheel themselves) scrolls it.
/// </summary>
public sealed class WheelScroll : IMessageFilter
{
    private const int WM_MOUSEWHEEL = 0x020A;
    private static readonly List<(Control Area, Action<int> Scroll)> Areas = [];
    private static bool _installed;

    /// <summary>Has the wheel over <paramref name="area"/> call <paramref name="scroll"/> with its delta (120 a notch, up positive).</summary>
    public static void Register(Control area, Action<int> scroll)
    {
        if (!_installed)
        {
            Application.AddMessageFilter(new WheelScroll());
            _installed = true;
        }
        Areas.Add((area, scroll));
        area.Disposed += (_, _) => Areas.RemoveAll(a => a.Area == area);
    }

    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point p);

    /// <summary>Takes a wheel turn over a registered area (and not over a control that uses it) and scrolls the area.</summary>
    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg != WM_MOUSEWHEEL) return false;
        return Route(Control.FromChildHandle(WindowFromPoint(Cursor.Position)), (short)((long)m.WParam >> 16 & 0xFFFF));
    }

    /// <summary>Scrolls the registered area that <paramref name="under"/> is in by <paramref name="delta"/>; false if none takes it.</summary>
    internal static bool Route(Control? under, int delta)
    {
        for (var c = under; c is not null; c = c.Parent)
        {
            if (c is UpDownBase or ComboBox or SearchDropDown) return false; // they change their value with it
            foreach (var (area, scroll) in Areas)
            {
                if (area != c || !area.Visible) continue;
                scroll(delta);
                return true;
            }
        }
        return false;
    }
}
