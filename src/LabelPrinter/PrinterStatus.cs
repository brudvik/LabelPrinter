using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace LabelPrinter;

public enum PrinterPower { Unknown, Off, On }

/// <summary>What the printer said about itself.</summary>
/// <param name="BatteryPercent">null when it did not say.</param>
/// <param name="PaperOk">true = labels loaded, false = no labels (also reported while the lid is open), null = did not say.</param>
/// <param name="CoverOpen">true = lid open, false = closed, null = did not say.</param>
/// <param name="Firmware">e.g. "2.2.6".</param>
public sealed record PrinterState(PrinterPower Power, int? BatteryPercent = null, bool? PaperOk = null,
    bool? CoverOpen = null, string? Firmware = null, string? Detail = null)
{
    public override string ToString() => Power switch
    {
        PrinterPower.On => Strings.StateOn +
            (BatteryPercent is int b ? string.Format(Strings.StateBattery, b) : "") +
            (CoverOpen == true ? Strings.StateLidOpen
                : PaperOk switch { true => Strings.StateLabelsOk, false => Strings.StateNoLabels, _ => "" }),
        PrinterPower.Off => Strings.StateOff,
        _ => Strings.StateUnknown + (Detail is null ? "" : $" ({Detail})"),
    };
}

/// <summary>
/// Asks the printer directly over USB how it is. The M110 stays visible to Windows while switched off
/// (it charges over the cable), but then it does not answer status queries.
/// </summary>
public static class PrinterStatus
{
    // GUID_DEVINTERFACE_USBPRINT
    private static readonly Guid UsbPrintInterface = new("28d78fad-5a12-11d1-ae5b-0000f803a8c2");

    /// <summary>The USB ids of the M110S as Windows sees it.</summary>
    private const string DeviceId = "vid_0483&pid_5740";

    private static readonly byte[] QueryBattery = [0x1F, 0x11, 0x08]; // reply 1A 04 <percent>
    private static readonly byte[] QueryPaper = [0x1F, 0x11, 0x11];   // reply 1A 06 <0x89 = labels in, 0x88 = none>
    private static readonly byte[] QueryCover = [0x1F, 0x11, 0x12];   // reply 1A 05 <0x98 = closed, 0x99 = open>
    private static readonly byte[] QueryFirmware = [0x1F, 0x11, 0x07]; // reply 1A 07 <major> <minor> <patch>
    // Tested on an M110S with firmware 2.2.6. 1F 11 0A/0B/26 SET the paper type: never send those as queries.

    public static async Task<PrinterState> QueryAsync(CancellationToken ct = default)
    {
        string? path = FindDevicePath();
        if (path is null)
            return new PrinterState(PrinterPower.Unknown, Detail: Strings.StateNotConnected);

        using var handle = CreateFile(path, GenericRead | GenericWrite, FileShareRead | FileShareWrite,
            IntPtr.Zero, OpenExisting, FileFlagOverlapped, IntPtr.Zero);
        if (handle.IsInvalid)
            return new PrinterState(PrinterPower.Unknown, Detail: Strings.StateBusy); // e.g. the spooler is printing

        await using var stream = new FileStream(handle, FileAccess.ReadWrite, 1, isAsync: true);

        await ReadFor(stream, 150, ct); // throw away anything left over

        var replies = new List<byte>();
        foreach (var query in new[] { QueryBattery, QueryPaper, QueryCover, QueryFirmware })
        {
            using (var wcts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                wcts.CancelAfter(1000);
                try { await stream.WriteAsync(query, wcts.Token); }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return new(PrinterPower.Off); }
            }
            replies.AddRange(await ReadFor(stream, 400, ct));
        }

        return Parse(replies);
    }

    /// <summary>Reads the 1A-prefixed replies; anything else (echoes, noise) is ignored.</summary>
    internal static PrinterState Parse(IReadOnlyList<byte> r)
    {
        int? battery = null;
        bool? paper = null, cover = null;
        string? firmware = null;
        bool any = false;
        for (int i = 0; i + 2 < r.Count; i++)
        {
            if (r[i] != 0x1A) continue;
            any = true;
            switch (r[i + 1])
            {
                case 0x04: battery = Math.Clamp((int)r[i + 2], 0, 100); i += 2; break;
                case 0x06: paper = r[i + 2] switch { 0x89 => true, 0x88 => false, _ => paper }; i += 2; break;
                case 0x05: cover = r[i + 2] switch { 0x99 => true, 0x98 => false, _ => cover }; i += 2; break;
                case 0x07 when i + 4 < r.Count: firmware = $"{r[i + 2]}.{r[i + 3]}.{r[i + 4]}"; i += 4; break;
            }
        }
        return any ? new PrinterState(PrinterPower.On, battery, paper, cover, firmware) : new PrinterState(PrinterPower.Off);
    }

    /// <summary>Collects whatever the printer sends within the given time.</summary>
    private static async Task<byte[]> ReadFor(FileStream s, int ms, CancellationToken ct)
    {
        var all = new List<byte>();
        var until = DateTime.UtcNow.AddMilliseconds(ms);
        var buf = new byte[64];
        while (DateTime.UtcNow < until)
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(Math.Max(1, (int)(until - DateTime.UtcNow).TotalMilliseconds));
            try
            {
                int n = await s.ReadAsync(buf, cts.Token);
                if (n == 0) break;
                all.AddRange(buf.AsSpan(0, n).ToArray());
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { break; }
        }
        return all.ToArray();
    }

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
                        if (path.Contains(DeviceId, StringComparison.OrdinalIgnoreCase)) return path;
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
