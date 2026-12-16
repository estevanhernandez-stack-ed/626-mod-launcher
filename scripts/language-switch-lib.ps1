# L8a: helpers for driving and checking a live language switch. Dot-source after uia-lib.ps1.

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class L8aTrayWindows
{
    private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    public static int Count(int pid, string className)
    {
        var n = 0;
        EnumWindows((h, l) =>
        {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p == (uint)pid)
            {
                var sb = new StringBuilder(256);
                GetClassName(h, sb, 256);
                if (sb.ToString() == className) n++;
            }
            return true;
        }, IntPtr.Zero);
        return n;
    }
}
'@

$script:SettingsPath = Join-Path $env:APPDATA 'ModManagerBuilder\app-settings.json'
$script:GamesPath = Join-Path $env:APPDATA 'ModManagerBuilder\games.json'

function Get-TrayWindowCount([int]$ProcessId) {
    # TrayIcon makes one hidden top-level window of this class per icon (src/ModManager.App/Services/TrayIcon.cs).
    [L8aTrayWindows]::Count($ProcessId, 'ModManager.App.TrayIcon')
}

function Get-ReswValue([string]$Culture, [string]$Key) {
    $file = Join-Path $PSScriptRoot "..\src\ModManager.App\Strings\$Culture\Resources.resw"
    $node = ([xml](Get-Content -LiteralPath $file -Raw -Encoding UTF8)).root.data | Where-Object { $_.name -eq $Key } | Select-Object -First 1
    if (-not $node) { throw "no key $Key in $Culture" }
    return [string]$node.value
}

function Save-SettingsFile([string]$To) {
    if (Test-Path -LiteralPath $script:SettingsPath) { Copy-Item -LiteralPath $script:SettingsPath -Destination $To -Force; return $true }
    return $false
}

function Restore-SettingsFile([string]$From, [bool]$Existed) {
    # Put the person's settings back as they were: the run changed language and closeToTray. Temp then move.
    if ($Existed) {
        $tmp = "$($script:SettingsPath).l8a-tmp"
        Copy-Item -LiteralPath $From -Destination $tmp -Force
        Move-Item -LiteralPath $tmp -Destination $script:SettingsPath -Force
    }
    elseif (Test-Path -LiteralPath $script:SettingsPath) { Remove-Item -LiteralPath $script:SettingsPath -Force }
}

function Get-Sha256([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { return $null }
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}

function Send-ProbeAction([string]$ProbeFolder, [string]$Action) {
    $tmp = Join-Path $ProbeFolder 'request.tmp'
    [System.IO.File]::WriteAllText($tmp, "{ `"action`": `"$Action`" }", (New-Object System.Text.UTF8Encoding($false)))
    Move-Item -LiteralPath $tmp -Destination (Join-Path $ProbeFolder 'request.json') -Force
}

function Wait-For([scriptblock]$Test, [int]$TimeoutSec = 20) {
    $end = (Get-Date).AddSeconds($TimeoutSec)
    while ((Get-Date) -lt $end) { $v = & $Test; if ($v) { return $v }; Start-Sleep -Milliseconds 300 }
    return $null
}

function Open-Settings($Root) {
    Invoke-Node (Find-ById (Get-Tree $Root) 'SettingsButton')
    if (-not (Wait-For { Test-ModalOpen -Root $Root })) { throw 'Settings did not open' }
}

function Select-Language($Root, [string]$Tag) {
    $box = Wait-For { Find-ById (Get-Tree $Root) 'SettingsLanguage' }
    if (-not $box) { throw 'SettingsLanguage not found' }
    Expand-Node $box; Wait-Idle 800
    $p = $box.GetCurrentPattern([System.Windows.Automation.ItemContainerPattern]::Pattern)
    $item = $p.FindItemByProperty($null, [System.Windows.Automation.AutomationElement]::AutomationIdProperty, "SettingsLanguageItem.$Tag")
    if (-not $item) { throw "no language item $Tag" }
    Select-Realized $item
}

function Switch-Language($Process, $Root, [string]$Tag) {
    # Pick through the picker, then wait for the new window: a new handle, and Settings reopened on it.
    $old = $Process.MainWindowHandle
    Select-Language $Root $Tag
    $hwnd = Wait-For { $Process.Refresh(); if ($Process.MainWindowHandle -ne 0 -and $Process.MainWindowHandle -ne $old) { $Process.MainWindowHandle } } 30
    if (-not $hwnd) { throw "no new window after picking $Tag" }
    $root = [System.Windows.Automation.AutomationElement]::FromHandle([IntPtr]$hwnd)
    if (-not (Wait-For { Test-ModalOpen -Root $root } 20)) { throw "Settings did not reopen after picking $Tag" }
    return $root
}
