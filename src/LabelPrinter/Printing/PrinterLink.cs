namespace LabelPrinter;

/// <summary>
/// The way to reach the printer: over the USB cable, or over Bluetooth to a paired printer.
/// The printer speaks the same commands either way; only the connection differs.
/// </summary>
/// <param name="BluetoothAddress">The paired printer's Bluetooth address; null for USB.</param>
public readonly record struct PrinterPort(ulong? BluetoothAddress)
{
    /// <summary>The printer on the USB cable.</summary>
    public static PrinterPort Usb => default;

    /// <summary>Whether this is a Bluetooth connection.</summary>
    public bool IsBluetooth => BluetoothAddress is not null;
}

/// <summary>An open two-way connection to the printer, over USB or Bluetooth.</summary>
public interface IPrinterLink : IAsyncDisposable
{
    /// <summary>Sends bytes. Returns false if the printer stopped taking them within the timeout.</summary>
    Task<bool> WriteAsync(ReadOnlyMemory<byte> data, TimeSpan timeout, CancellationToken ct = default);

    /// <summary>Collects whatever the printer sends within the given time.</summary>
    Task<byte[]> ReadForAsync(TimeSpan time, CancellationToken ct = default);
}

/// <summary>Opens a connection to the printer by whichever way <see cref="PrinterPort"/> says.</summary>
public static class PrinterLink
{
    /// <summary>Opens the printer, or tells why it could not (as a message for the user).</summary>
    public static async Task<(IPrinterLink? Link, string? Problem)> OpenAsync(PrinterPort port, CancellationToken ct = default)
    {
        if (port.BluetoothAddress is ulong address)
            return await BluetoothPrinterConnection.OpenAsync(address, ct);
        var (usb, problem) = UsbPrinterConnection.Open();
        return (usb, problem);
    }
}
