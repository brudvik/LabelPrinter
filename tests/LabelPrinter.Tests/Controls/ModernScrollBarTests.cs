using System.Runtime.InteropServices;

namespace LabelPrinter.Tests;

/// <summary>The app's own scroll bar: it counts as VScrollBar does, drags, pages, and takes the wheel over its area.</summary>
public class ModernScrollBarTests
{
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    private static IntPtr At(int x, int y) => (IntPtr)((y << 16) | (x & 0xFFFF));

    private static ModernScrollBar Bar(int content, int view) =>
        new() { Height = 200, Maximum = content - 1, LargeChange = view, SmallChange = 10 };

    [Fact]
    public void The_value_stays_between_the_top_and_the_content_s_end_in_view()
    {
        using var bar = Bar(content: 500, view: 200);
        bar.Value = 1000;
        Assert.Equal(300, bar.Value);
        bar.Value = -5;
        Assert.Equal(0, bar.Value);
        bar.Wheel(-120); // a notch down: three small steps
        Assert.Equal(30, bar.Value);
    }

    [Fact]
    public void Dragging_the_thumb_and_clicking_the_track_scroll() => UiThread.Run(() =>
    {
        using var form = new Form { ClientSize = new Size(100, 220) };
        var bar = Bar(content: 400, view: 200);
        bar.Location = Point.Empty;
        form.Controls.Add(bar);
        form.Show();
        int changes = 0;
        bar.ValueChanged += (_, _) => changes++;

        // The thumb is half the track long at the top: take it at its middle and pull it to the bottom.
        SendMessage(bar.Handle, 0x0201, 1, At(5, 40));   // left button down
        SendMessage(bar.Handle, 0x0200, 1, At(5, 300));  // move, button held
        SendMessage(bar.Handle, 0x0202, 0, At(5, 300));  // up
        Assert.Equal(200, bar.Value);
        Assert.True(changes > 0);

        SendMessage(bar.Handle, 0x0201, 1, At(5, 20));   // on the track above the thumb: a page up
        SendMessage(bar.Handle, 0x0202, 0, At(5, 20));
        Assert.Equal(0, bar.Value);
    });

    [Fact]
    public void The_wheel_over_an_area_scrolls_it_but_not_over_a_number_field() => UiThread.Run(() =>
    {
        using var form = new Form();
        var area = new Panel { Dock = DockStyle.Fill };
        var inside = new Panel();
        var number = new NumericUpDown();
        inside.Controls.Add(number);
        area.Controls.Add(inside);
        form.Controls.Add(area);
        form.Show();
        int scrolled = 0;
        WheelScroll.Register(area, d => scrolled += d);

        Assert.True(WheelScroll.Route(inside, -120));
        Assert.Equal(-120, scrolled);
        Assert.False(WheelScroll.Route(number, -120));
        Assert.False(WheelScroll.Route(form, -120));
        Assert.Equal(-120, scrolled);
    });
}
