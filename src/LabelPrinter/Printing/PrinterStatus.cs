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
/// Asks the printer directly, over USB or Bluetooth, how it is. Over USB the M110 stays visible to Windows while
/// switched off (it charges over the cable), but then it does not answer status queries.
/// </summary>
public static class PrinterStatus
{
    private static readonly byte[] QueryBattery = [0x1F, 0x11, 0x08]; // reply 1A 04 <percent>
    private static readonly byte[] QueryPaper = [0x1F, 0x11, 0x11];   // reply 1A 06 <0x89 = labels in, 0x88 = none>
    private static readonly byte[] QueryCover = [0x1F, 0x11, 0x12];   // reply 1A 05 <0x98 = closed, 0x99 = open>
    private static readonly byte[] QueryFirmware = [0x1F, 0x11, 0x07]; // reply 1A 07 <major> <minor> <patch>
    // Tested on an M110S with firmware 2.2.6. 1F 11 0A/0B/26 SET the paper type: never send those as queries.

    /// <summary>Asks the printer at <paramref name="port"/> for battery, labels, lid and firmware.</summary>
    public static async Task<PrinterState> QueryAsync(PrinterPort port = default, CancellationToken ct = default)
    {
        var (usb, problem) = await PrinterLink.OpenAsync(port, ct);
        if (usb is null)
            // Over Bluetooth, a printer that cannot be reached is most likely switched off.
            return port.IsBluetooth ? new PrinterState(PrinterPower.Off, Detail: problem) : new PrinterState(PrinterPower.Unknown, Detail: problem);

        await using (usb)
        {
            await usb.ReadForAsync(TimeSpan.FromMilliseconds(150), ct); // throw away anything left over

            var replies = new List<byte>();
            foreach (var query in new[] { QueryBattery, QueryPaper, QueryCover, QueryFirmware })
            {
                if (!await usb.WriteAsync(query, TimeSpan.FromSeconds(1), ct))
                    return new PrinterState(PrinterPower.Off);
                replies.AddRange(await usb.ReadForAsync(TimeSpan.FromMilliseconds(400), ct));
            }
            return Parse(replies);
        }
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
}
