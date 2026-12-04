[← Back to the README](../README.md)

# Printing

## Three ways to the printer

| Connection | How | Notes |
|---|---|---|
| **USB, direct** | Plug in the cable | No driver: the app sends the printer's own commands, as the driver would. Live status. |
| **Bluetooth** | The Bluetooth button on the **Printer** tab finds the printer and pairs it (Windows asks for approval once) | No cable. The same commands and live status as over USB. |
| **Windows printer** | Pick the printer's driver (or any Windows printer) in the printer list | Uses the Windows print system, like any other program |

The printer list on the **Printer** tab shows the printers found, and the app picks the one used last.

![The Printer tab: the printer list, Bluetooth, settings; print, preview, print again, calibration; the counter's first number](images/main-printertab.png)

## Status

Over USB and Bluetooth the status bar shows the printer's state as it changes: ready or off, labels loaded or
empty, the lid open, the battery level, and the firmware version. The app checks before it prints: it says so if the
printer is off or its lid is open, and asks first if it has no labels.

## Before printing: the preview

**Print preview** (Ctrl+Shift+P) shows every label in the job as the printer will print it, dot for dot: each
copy, each row of a [list](lists.md) and each counter value. The **View** tab can also show the printer's dots on
the label while you design it.

![The print preview of a job from a list](images/preview.png)

## Printer settings

The settings button beside the printer list holds:

- **Offset**: a sideways fine adjustment in millimetres, if the print lands slightly off the label.
- **Darkness**: from 1 (lightest) through 6 (normal, as the driver) to 15 (darkest), for direct printing.
- **Printer model**: the M110 / M110S, or a related model (not tested yet; print one label first to check where
  it lands).
- **Print calibration**: prints a ruler across the label; you type which numbers sit at the label's edges, and
  the app works out the offset.

Labels narrower than the 48 mm print head are placed where the cassette holds them, so they come out centred
on the label.

## Copies, numbering and printing again

- **Copies** on the **Home** tab prints the label as many times as you ask, or per row from a list's column.
- **From no.** on the **Printer** tab sets where `{counter}` starts, and it moves on by itself after each job.
- **Print again** sends the last job once more, for when a label jammed or one more is needed.

> **Note:** the app was tested with the Clas Ohlson BT-M110 (an M110S with firmware 2.2.6). See the
> [supported printers](../README.md#supported-printers).
