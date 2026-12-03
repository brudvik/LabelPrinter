using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace LabelPrinter;

/// <summary>
/// A direct line to the M110S over USB, through Windows' own USB printer class driver (usbprint.sys).
/// Works without the printer maker's driver. Used both for status queries and for printing.
/// </summary>
public sealed class UsbPrinterConnection : IAsyncDisposable
{
    // GUID_DEVINTERFACE_USBPRINT
    private static readonly Guid UsbPrintInterface = new("28d78fad-5a12-11d1-ae5b-0000f803a8c2");

    /// <summary>
    /// USB ids (as in the device path) of printers in the Phomemo M110 family, which all speak the same commands:
    /// <list type="bullet">
    /// <item><c>vid_0483&amp;pid_5740</c>: the M110S sold by Clas Ohlson as BT-M110. Tested.</item>
    /// <item><c>vid_0493&amp;pid_8760</c>: reported for a Phomemo-branded M110 (phomemo-tools issue 13). Not tested.</item>
    /// </list>
    /// </summary>
    internal static readonly string[] KnownDeviceIds = ["vid_0483&pid_5740", "vid_0493&pid_8760"];

    /// <summary>Whether a USB printer's device path belongs to a printer this app knows how to drive.</summary>
    internal static bool IsKnownPrinter(string devicePath) =>
        KnownDeviceIds.Any(id => devicePath.Contains(id, StringComparison.OrdinalIgnoreCase));

    private readonly FileStream _stream;

    private UsbPrinterConnection(FileStream stream) => _stream = stream;

    /// <summary>Whether the printer is plugged in (it may still be switched off).</summary>
    public static bool IsConnected => FindDevicePath() is not null;

    /// <summary>Opens the printer, or tells why it could not.</summary>
    public static (UsbPrinterConnection? Connection, string? Problem) Open()
    {
        string? path = FindDevicePath();
        if (path is null)
            return (null, Strings.StateNotConnected);

        var handle = CreateFile(path, GenericRead | GenericWrite, FileShareRead | FileShareWrite,
            IntPtr.Zero, OpenExisting, FileFlagOverlapped, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return (null, Strings.StateBusy); // e.g. the Windows spooler is printing to it
        }
        return (new UsbPrinterConnection(new FileStream(handle, FileAccess.ReadWrite, 1, isAsync: true)), null);
    }

    /// <summary>Sends bytes. Returns false if the printer stopped taking them within the timeout.</summary>
    public async Task<bool> WriteAsync(ReadOnlyMemory<byte> data, TimeSpan timeout, CancellationToken ct = default)
    {
        // In pieces, so a stuck printer is noticed within one piece's timeout.
        const int Piece = 4096;
        for (int offset = 0; offset < data.Length; offset += Piece)
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);
            try
            {
                await _stream.WriteAsync(data.Slice(offset, Math.Min(Piece, data.Length - offset)), cts.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Collects whatever the printer sends within the given time.</summary>
    public async Task<byte[]> ReadForAsync(TimeSpan time, CancellationToken ct = default)
    {
        var all = new List<byte>();
        var until = DateTime.UtcNow + time;
        var buf = new byte[64];
        while (DateTime.UtcNow < until)
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(Math.Max(1, (int)(until - DateTime.UtcNow).TotalMilliseconds));
            try
            {
                int n = await _stream.ReadAsync(buf, cts.Token);
                if (n == 0) break;
                all.AddRange(buf.AsSpan(0, n).ToArray());
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { break; }
        }
        return all.ToArray();
    }

    public ValueTask DisposeAsync() => _stream.DisposeAsync();

    private static string? FindDevicePath()
    {
        var g = UsbPrintInterface;
        var set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
        if (set == IntPtr.Zero || set == new IntPtr(-1)) return null;
        try
        {
            for (uint i = 0; ; i++)
            {
                var d = new SpDeviceInterfaceData { cbSize = Marshal.SizeOf<SpDeviceInterfaceData>() };
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) return null;
                SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out int size, IntPtr.Zero);
                var mem = Marshal.AllocHGlobal(size);
                try
                {
                    // cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA_W: 8 on 64-bit, 6 on 32-bit.
                    Marshal.WriteInt32(mem, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetail(set, ref d, mem, size, out _, IntPtr.Zero))
                    {
                        string path = Marshal.PtrToStringUni(mem + 4)!;
                        if (IsKnownPrinter(path)) return path;
                    }
                }
                finally { Marshal.FreeHGlobal(mem); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    private const uint GenericRead = 0x80000000, GenericWrite = 0x40000000;
    private const uint FileShareRead = 1, FileShareWrite = 2, OpenExisting = 3, FileFlagOverlapped = 0x40000000;
    private const int DigcfPresent = 0x2, DigcfDeviceInterface = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDeviceInterfaceData { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr parent, int flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr devInfo, ref Guid g, uint index, ref SpDeviceInterfaceData data);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SpDeviceInterfaceData data, IntPtr detail, int size, out int required, IntPtr devInfo);
    [DllImport("setupapi.dll")]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sa, uint creation, uint flags, IntPtr template);
}
