# Makes the documentation's screenshots (docs/images) and demo files (docs/demo) again.
#
# Runs a debug build in snapshot mode: the app draws its own window and dialogs to PNG files, so nothing
# has to be on screen and no one has to click. It uses a fresh settings folder of its own (English, dark,
# a fixed window size), so your own settings, labels and templates are never read or changed, and it
# never prints: the job list in the pictures prints to a stand-in that only says yes.
#
# Usage:  dotnet build; .\tools\docs-screenshots.ps1 [-Exe <path to a debug LabelPrinter.exe>]
param([string]$Exe = "")

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
if (-not $Exe) { $Exe = Join-Path $root "src\LabelPrinter\bin\Debug\net10.0-windows10.0.19041.0\LabelPrinter.exe" }
if (-not (Test-Path $Exe)) { throw "No debug build at ${Exe}: run 'dotnet build' first." }

$images = Join-Path $root "docs\images"
$demo = Join-Path $root "docs\demo"
New-Item -ItemType Directory -Force $images, $demo | Out-Null
$work = Join-Path ([IO.Path]::GetTempPath()) ("labelprinter-docs-" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
$shots = Join-Path $work "shots"
New-Item -ItemType Directory -Force $shots | Out-Null

function Invoke-Snapshots([string]$Theme, [string]$Steps) {
    $settings = Join-Path $work "settings-$Theme"
    if (Test-Path $settings) { Remove-Item -Recurse -Force $settings }
    New-Item -ItemType Directory -Force $settings | Out-Null
    # A fresh settings folder per run: no open tabs, no recent files, no templates of anyone's.
    $json = '{ "Language": "en", "Theme": "' + $Theme + '", "WindowBounds": [60, 40, 1440, 900], "WindowMaximized": false }'
    [IO.File]::WriteAllText((Join-Path $settings "settings.json"), $json)
    $env:LABELPRINTER_SETTINGS_DIR = $settings
    $env:LABELPRINTER_SNAPSHOT_DIR = $shots
    $env:LABELPRINTER_SNAPSHOT_PREFIX = $Theme
    $env:LABELPRINTER_SNAPSHOT_STEPS = $Steps
    Remove-Item Env:LABELPRINTER_TEXT_SCALE -ErrorAction SilentlyContinue
    $p = Start-Process $Exe -PassThru
    if (-not $p.WaitForExit(300000)) { $p.Kill(); throw "The snapshot run ($Theme) did not finish." }
}

$open = (@("Product label", "Shipping label", "Asset tag", "Freezer label", "Guest Wi-Fi", "Name badge") |
    ForEach-Object { "open=$demo\$_.label" }) -join ","

# The demo set, the logo, and every part of the app in dark mode.
Invoke-Snapshots "dark" ("makedemo=$demo,logo=$images\logo.png,$open," +
    "slot=0,select=2,wait=800,main-hero," +
    "preview,demolist,jobs,autosettings,templates,motifs,about,menu=0," +
    "slot=1,wait=600,main-shipping," +
    "slot=2,select=1,wait=600,main-codes," +
    "slot=3,select=1,wait=600,main-pictures," +
    "slot=4,wait=600,main-wifi," +
    "slot=5,wait=600,main-badge," +
    "slot=0,tab=1,wait=600,main-inserttab,tab=2,wait=600,main-designtab,tab=5,wait=600,main-viewtab," +
    "tab=4,wait=600,main-jobstab,tab=3,wait=600,main-printertab,tab=0,keytips=1,wait=600,main-keytips")
# The main window in light mode, for comparison.
Invoke-Snapshots "light" ("$open,slot=0,select=2,wait=800,main-hero")

Remove-Item Env:LABELPRINTER_SETTINGS_DIR, Env:LABELPRINTER_SNAPSHOT_DIR, Env:LABELPRINTER_SNAPSHOT_PREFIX, Env:LABELPRINTER_SNAPSHOT_STEPS -ErrorAction SilentlyContinue

# dark-main-hero.png -> main-hero.png (dark is the documentation's look); light-… keeps its prefix.
foreach ($f in Get-ChildItem $shots -Filter *.png) {
    $name = if ($f.Name.StartsWith("dark-")) { $f.Name.Substring(5) } else { $f.Name }
    Copy-Item $f.FullName (Join-Path $images $name) -Force
}
$errors = Get-ChildItem $shots -Filter *errors.txt
if ($errors) { $errors | ForEach-Object { Get-Content $_.FullName }; throw "Some steps failed (above)." }
Remove-Item -Recurse -Force $work
"Screenshots in $images"
