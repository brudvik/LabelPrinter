[← Back to the README](../README.md)

# Automation: printing for other programs

Label Printer can print for other programs: a web shop that prints a shipping label for every order, a script
that prints asset tags, a spreadsheet that drops tomorrow's price labels in a folder. Every request becomes a
**job** in the **job list**, and every job prints with one of **your templates** (any label saved with
**File › Save as template**), filled in with the request's values.

There are three ways in, and all of them are **off until you turn them on**:

| Way in | How | For |
|---|---|---|
| **Watched folder** | Put a CSV or Excel file in `Inbox\<template>\` | People, spreadsheets, other programs that write files |
| **Command line** | `LabelPrinter.exe print --template … --data …` | Scripts and scheduled tasks |
| **Web address (HTTP)** | `POST http://localhost:5310/print` with a key | Programs on the same PC, e.g. a shop system |

## The Jobs tab

![The Jobs tab: the job list, pause; the folder and the settings](images/main-jobstab.png)

**Job list** opens the list of jobs, **Pause** holds all jobs until you resume, **Folder** opens the watched folder,
and **Settings** turns the ways in on and off. The status bar shows when jobs are waiting.

## The job list

![The job list with jobs from the folder, the web address and the command line: printed, failed, in line and waiting for approval](images/jobs.png)

Each job shows where it came from, what it was (the file, program or command), the template, how many labels,
and how it went: **in line**, **waiting for you** (when each job must be approved), **printing**, **printed**,
**failed** (with the reason) or **cancelled**. Select a job to **print** it, **cancel** it or print it **again**.

## Settings

![The settings for jobs: the watched folder, the web address with its key, and how jobs run](images/autosettings.png)

- **Watched folder**: on or off, and where it is.
- **Web address (HTTP)**: on or off, the port (5310 unless changed), and the key programs must send. **Copy**
  copies the key; **New key** makes a new one, after which the old one no longer works.
- **Each job waits until I let it print**: a job waits in the list for you to approve it.
- **At most this many labels per job**: a larger job is turned away, so a mistake cannot empty the roll.
- **Keep running beside the clock when the window is closed**: closing the window leaves the app in the
  notification area, still taking jobs. Right-click its icon to open the
  window or the job list, pause jobs, or quit.
- **Start when I sign in to Windows**: the app starts hidden beside the clock, ready for jobs.

The last two can only be turned on while a way in is on: without one, there is nothing to keep running for.

## Watched folder

When the folder is on, it has a folder for each of your templates: `Inbox\Jam\`, `Inbox\Shipping label\` and so
on. A CSV or Excel file put in a template's folder prints one label per row, with the columns as the template's
fields.

- A printed file moves to the template folder's **Done** folder.
- A file that failed, or whose job was cancelled, moves to **Failed**, with a `.txt` note beside it saying why.
- Files put there while the app was not running are printed when it starts.

## Command line

```powershell
# One label per row of a list
LabelPrinter.exe print --template "Product label" --data today.csv --copies 2

# A single label, with its fields given on the command line
LabelPrinter.exe print --template "Address" --field "Name=Ingrid Solberg" --field "Street=Bryggeveien 7"
```

| Option | Meaning |
|---|---|
| `--template <name>` | The template to print (required) |
| `--data <file>` | A CSV or Excel list: one label per row |
| `--field <name>=<value>` | A field's value, for a single label (repeat for each field) |
| `--copies <n>` | Copies of each label |

If the app is already running, the job goes to it; otherwise the app starts (hidden, if it is set to run beside
the clock) and takes the job itself. The command exits with **0** when the job was taken and **2** when the
command was wrong, with the reason on the console. The Norwegian forms work too: `skriv-ut --mal … --liste …
--antall … --felt …`.

## Web address (HTTP API)

The web address is for programs on the **same PC** only: it listens on `localhost`, and no other machine can
reach it. Every request must carry the key in the `X-Api-Key` header (never in the address, where it would end
up in logs). Answers are JSON.

| Request | Answer |
|---|---|
| `GET /status` | Whether a printer is ready, whether jobs are paused, how many wait |
| `GET /templates` | Your templates and the fields each one needs |
| `POST /print` | Takes a job: `202` with its number, `400` if the body cannot be read, `422` if it was turned away |
| `GET /jobs/<number>` | How a job is going |

A request without the right key gets `401`.

```powershell
$key = "<the key from Settings>"
$body = @{
    template = "Product label"
    rows     = @(
        @{ Product = "Wild Blueberry Jam"; Size = "350 g"; BestBefore = "31.10.2027"; Price = "59,90"; EAN = "2001234000017" }
    )
    copies   = 2
} | ConvertTo-Json -Depth 4

Invoke-RestMethod -Method Post -Uri http://localhost:5310/print -Headers @{ "X-Api-Key" = $key } `
    -ContentType "application/json" -Body $body
```

```json
{ "id": 7, "status": "queued", "template": "Product label", "labels": 2, "message": null }
```

For a single label, send `"fields": { "Product": "…" }` instead of `rows`. Values may be text, numbers or
true/false. The job's `status` is one of `queued`, `needsapproval`, `printing`, `done`, `failed` and `cancelled`.

```bash
curl -H "X-Api-Key: $KEY" http://localhost:5310/jobs/7
```
