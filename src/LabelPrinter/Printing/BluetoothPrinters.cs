using System.Globalization;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace LabelPrinter;

/// <summary>A Bluetooth printer found nearby or already paired with this PC.</summary>
/// <param name="Address">Its Bluetooth address, which stays the same; used to connect.</param>
/// <param name="Name">The name it gives itself; a Phomemo M110 calls itself "Q" and a serial number.</param>
/// <param name="Paired">Whether Windows already knows it (paired once, no approval needed again).</param>
public sealed record BluetoothPrinterInfo(ulong Address, string Name, bool Paired);

/// <summary>
/// Finds Bluetooth printers and pairs with them, through Windows' own Bluetooth support.
/// <para>
/// Pairing a new device always needs the user's approval in Windows: that is a safety rule, so no program can
/// connect to devices nearby unnoticed. Once paired, Windows remembers the printer and connecting needs nothing
/// more. The M110 pairs with a simple confirmation, no PIN; "0000" is offered if a printer asks for one.
/// </para>
/// </summary>
public static class BluetoothPrinters
{
    // Device properties Windows can report for a Bluetooth device found by a search.
    private const string AddressProperty = "System.Devices.Aep.DeviceAddress";
    private const string MajorClassProperty = "System.Devices.Aep.Bluetooth.Cod.Major";
    private const string PairedProperty = "System.Devices.Aep.IsPaired";

    /// <summary>"Major device class" for imaging devices (printers, scanners, cameras) in Bluetooth's class of device.</summary>
    private const uint ImagingMajorClass = 6;

    /// <summary>
    /// Lists printers paired with this PC (<paramref name="paired"/> true; instant), or printers nearby that are
    /// not paired yet (false; Windows searches the air for about half a minute). Only devices that call
    /// themselves imaging devices are listed, so phones, headphones and the like are left out.
    /// </summary>
    public static async Task<List<BluetoothPrinterInfo>> FindAsync(bool paired, CancellationToken ct = default)
    {
        var found = new Dictionary<ulong, BluetoothPrinterInfo>();
        {
            var devices = await DeviceInformation.FindAllAsync(BluetoothDevice.GetDeviceSelectorFromPairingState(paired),
                [AddressProperty, MajorClassProperty, PairedProperty], DeviceInformationKind.AssociationEndpoint).AsTask(ct);
            foreach (var d in devices)
            {
                if (!TryParseAddress(d.Properties.TryGetValue(AddressProperty, out var a) ? a as string : null, out ulong address)
                    || found.ContainsKey(address))
                    continue;
                if (d.Properties.TryGetValue(MajorClassProperty, out var major) && major is not null
                    && Convert.ToUInt32(major, CultureInfo.InvariantCulture) != ImagingMajorClass)
                    continue;

                // A search often finds a device before its name; asking the device itself fills it in.
                string name = d.Name;
                if (string.IsNullOrWhiteSpace(name))
                {
                    try
                    {
                        using var device = await BluetoothDevice.FromBluetoothAddressAsync(address).AsTask(ct);
                        name = device?.Name ?? "";
                        if (device is not null && device.ClassOfDevice.MajorClass != BluetoothMajorClass.Imaging) continue;
                    }
                    catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException) { }
                }
                found[address] = new BluetoothPrinterInfo(address, string.IsNullOrWhiteSpace(name) ? FormatAddress(address) : name, paired);
            }
        }
        return [.. found.Values.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>
    /// Pairs with the printer (Windows asks the user to approve). Returns null when paired, or why it failed.
    /// </summary>
    public static async Task<string?> PairAsync(ulong address, CancellationToken ct = default)
    {
        using var device = await BluetoothDevice.FromBluetoothAddressAsync(address).AsTask(ct);
        if (device is null) return Strings.BtNotFound;
        var pairing = device.DeviceInformation.Pairing;
        if (pairing.IsPaired) return null;

        // Answer the printer's side of the pairing ourselves: a confirmation, or the usual PIN 0000.
        pairing.Custom.PairingRequested += (_, e) =>
        {
            if (e.PairingKind == DevicePairingKinds.ProvidePin) e.Accept("0000");
            else e.Accept();
        };
        var result = await pairing.Custom.PairAsync(
            DevicePairingKinds.ConfirmOnly | DevicePairingKinds.ProvidePin | DevicePairingKinds.ConfirmPinMatch,
            DevicePairingProtectionLevel.None).AsTask(ct);
        return result.Status is DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired
            ? null
            : string.Format(Strings.BtPairFailed, result.Status);
    }

    /// <summary>The address as Windows shows it: 95:4A:DE:51:3B:1F.</summary>
    public static string FormatAddress(ulong address) =>
        string.Join(":", Enumerable.Range(0, 6).Select(i => ((address >> (8 * (5 - i))) & 0xFF).ToString("X2")));

    /// <summary>Reads an address written as 95:4a:de:51:3b:1f, 95-4A-..., or plain hex digits.</summary>
    public static bool TryParseAddress(string? text, out ulong address)
    {
        address = 0;
        string hex = (text ?? "").Replace(":", "").Replace("-", "");
        return hex.Length == 12 && ulong.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out address);
    }
}
