<#
.SYNOPSIS
Drives the real, running app for tests that snapshots cannot do: document tabs, closing with unsaved
work, crash recovery. Never use it to print: the user tests printing.

.DESCRIPTION
One action per call, so a test is a short list of calls with checks between them:

  start            starts the Debug build and waits for its window
  shot <name>      saves the window as <name>.png in the shots folder (PrintWindow: works behind other windows)
  keys <keys>      brings the window forward and sends keys (SendKeys syntax: ^s is Ctrl+S, {TAB}, {BACKSPACE 3})
  click "<x> <y>"  clicks at x, y pixels from the window's top left corner (a field must have focus for keys)
  close            closes the window as the X does, and waits (any question it asks must be answered first)
  kill             ends the process at once, as a crash or power cut would (for crash recovery)
  tabs             what the settings hold about the open tabs

The main window is found by its title (ending in the app's name): a tooltip or dialog can otherwise be
taken for it. Dialogs do not take keys sent this way; click their buttons instead.

.EXAMPLE
./tools/drive-app.ps1 start; ./tools/drive-app.ps1 click "150 230"; ./tools/drive-app.ps1 keys "^{END} test"
#>
param(
    [Parameter(Mandatory)][ValidateSet("start", "shot", "keys", "click", "close", "kill", "tabs")][string]$Action,
    [string]$Arg = "",
    [string]$Shots = (Join-Path $env:TEMP "LabelPrinter-shots")
)

Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class AppWindow {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  public delegate bool P(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(P p, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  // The app's main window: its visible window whose title ends in the app's name (in either language).
  public static IntPtr MainOf(uint pid) { IntPtr found = IntPtr.Zero; EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p);
    if (p == pid && IsWindowVisible(h)) { var t = Title(h); if (t.EndsWith("Etikettskriver") || t.EndsWith("Label Printer")) found = h; } return true; }, IntPtr.Zero); return found; }
  public static string Title(IntPtr h) { var t = new System.Text.StringBuilder(256); GetWindowText(h, t, 256); return t.ToString(); }
}
"@

$exe = Join-Path $PSScriptRoot "..\src\LabelPrinter\bin\Debug\net10.0-windows10.0.19041.0\LabelPrinter.exe"
function Get-AppProcess { Get-Process LabelPrinter -ErrorAction SilentlyContinue | Select-Object -First 1 }
function Get-AppWindow {
    $p = Get-AppProcess
    if (-not $p) { return $null }
    $h = [AppWindow]::MainOf($p.Id)
    if ($h -eq [IntPtr]::Zero) { return $null }
    [pscustomobject]@{ Handle = $h; Title = [AppWindow]::Title($h); Process = $p }
}
function Get-WindowRect($h) { $r = New-Object AppWindow+RECT; [AppWindow]::GetWindowRect($h, [ref]$r) | Out-Null; $r }

switch ($Action) {
    "start" {
        Start-Process $exe
        for ($i = 0; $i -lt 40 -and -not (Get-AppWindow); $i++) { Start-Sleep -Milliseconds 250 }
        Start-Sleep -Seconds 2 # the first status query and layout settle
        "started: $([bool](Get-AppWindow))"
    }
    "shot" {
        $w = Get-AppWindow; $r = Get-WindowRect $w.Handle
        New-Item -ItemType Directory -Force $Shots | Out-Null
        $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $dc = $g.GetHdc(); [AppWindow]::PrintWindow($w.Handle, $dc, 2) | Out-Null; $g.ReleaseHdc($dc)
        $bmp.Save((Join-Path $Shots "$Arg.png")); $g.Dispose(); $bmp.Dispose()
        "title: $($w.Title)"
    }
    "keys" {
        $w = Get-AppWindow; [AppWindow]::SetForegroundWindow($w.Handle) | Out-Null; Start-Sleep -Milliseconds 400
        [System.Windows.Forms.SendKeys]::SendWait($Arg); Start-Sleep -Milliseconds 800
        "title: $((Get-AppWindow).Title)"
    }
    "click" {
        $w = Get-AppWindow; [AppWindow]::SetForegroundWindow($w.Handle) | Out-Null
        $r = Get-WindowRect $w.Handle; $xy = $Arg.Split(' ')
        [AppWindow]::SetCursorPos($r.L + [int]$xy[0], $r.T + [int]$xy[1]) | Out-Null; Start-Sleep -Milliseconds 200
        [AppWindow]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [AppWindow]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero) # left down, up
        Start-Sleep -Milliseconds 600
        "clicked"
    }
    "close" { $p = Get-AppProcess; $null = $p.CloseMainWindow(); "exited: $($p.WaitForExit(10000))" }
    "kill" { Get-AppProcess | Stop-Process -Force; "killed" }
    "tabs" {
        $settings = Get-Content (Join-Path $env:APPDATA "LabelPrinter\settings.json") -Raw -Encoding UTF8 | ConvertFrom-Json
        $tabs = @($settings.Tabs)
        $names = $tabs | ForEach-Object { if ($_.File) { $_.File } else { ($_.Document.Elements | Where-Object Kind -eq "Text" | Select-Object -First 1).Text } }
        "tabs $($tabs.Count), active $($settings.ActiveTab), running $($settings.Running): $($names -join ' | ')"
    }
}
