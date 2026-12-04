using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Rfcomm;
using Windows.Networking.Sockets;
using Windows.Storage.Streams;

namespace LabelPrinter;

/// <summary>
/// A connection to a paired printer over classic Bluetooth, through its serial port service (SPP / RFCOMM).
/// <para>
/// Found by testing an M110S (sold as Clas Ohlson BT-M110): over SPP it answers status queries and takes print
/// jobs exactly as over USB. It also offers Bluetooth LE (service FF00: write FF02, notify FF03), but sends
/// replies there only to a paired, encrypted link, so the serial service is used.
/// </para>
/// <para>
/// A connection takes about 0.3 s once paired, so one is opened per conversation, as with USB. Straight after
/// closing one, the printer may refuse the next for a moment: opening is retried once after a short pause.
/// </para>
/// </summary>
public sealed class BluetoothPrinterConnection : IPrinterLink
{
    private readonly StreamSocket _socket;

    private BluetoothPrinterConnection(StreamSocket socket) => _socket = socket;

    /// <summary>Connects to the paired printer at <paramref name="address"/>, or tells why it could not.</summary>
    public static async Task<(IPrinterLink? Link, string? Problem)> OpenAsync(ulong address, CancellationToken ct = default)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                using var device = await BluetoothDevice.FromBluetoothAddressAsync(address).AsTask(ct);
                if (device is null)
                    return (null, Strings.BtNotFound);

                // The cached service list is instant; ask the printer itself only if the cache has none.
                var services = await device.GetRfcommServicesForIdAsync(RfcommServiceId.SerialPort, BluetoothCacheMode.Cached).AsTask(ct);
                if (services.Services.Count == 0)
                    services = await device.GetRfcommServicesForIdAsync(RfcommServiceId.SerialPort, BluetoothCacheMode.Uncached).AsTask(ct);
                if (services.Services.Count == 0)
                    return (null, Strings.BtNotReachable);

                var service = services.Services[0];
                var socket = new StreamSocket();
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(TimeSpan.FromSeconds(8)); // a printer that is off never answers
                    await socket.ConnectAsync(service.ConnectionHostName, service.ConnectionServiceName).AsTask(timeout.Token);
                    return (new BluetoothPrinterConnection(socket), null);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && ex is OperationCanceledException or System.Runtime.InteropServices.COMException or ObjectDisposedException)
            {
                if (attempt >= 2) return (null, Strings.BtNotReachable);
                await Task.Delay(600, ct); // the printer may still be closing the last connection
            }
        }
    }

    /// <inheritdoc/>
    public async Task<bool> WriteAsync(ReadOnlyMemory<byte> data, TimeSpan timeout, CancellationToken ct = default)
    {
        // In pieces, so a printer that stops taking data is noticed within one piece's timeout.
        // Bluetooth's own flow control holds each write until the printer has room.
        const int Piece = 1024;
        for (int offset = 0; offset < data.Length; offset += Piece)
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);
            try
            {
                var piece = data.Slice(offset, Math.Min(Piece, data.Length - offset)).ToArray();
                await _socket.OutputStream.WriteAsync(piece.AsBuffer()).AsTask(cts.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return false;
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                return false; // the connection dropped: the printer was switched off or went out of range
            }
        }
        await _socket.OutputStream.FlushAsync().AsTask(ct);
        return true;
    }

    /// <inheritdoc/>
    public async Task<byte[]> ReadForAsync(TimeSpan time, CancellationToken ct = default)
    {
        var all = new List<byte>();
        var until = DateTime.UtcNow + time;
        while (DateTime.UtcNow < until)
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(Math.Max(1, (int)(until - DateTime.UtcNow).TotalMilliseconds));
            try
            {
                // Partial: return as soon as anything has arrived, rather than waiting for a full buffer.
                var buffer = await _socket.InputStream.ReadAsync(new Windows.Storage.Streams.Buffer(64), 64, InputStreamOptions.Partial)
                    .AsTask(cts.Token);
                if (buffer.Length == 0) break; // closed by the printer
                all.AddRange(buffer.ToArray());
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { break; }
            catch (System.Runtime.InteropServices.COMException) { break; }
        }
        return all.ToArray();
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        _socket.Dispose();
        return ValueTask.CompletedTask;
    }
}
