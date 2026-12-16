<#
.SYNOPSIS
  L8: checks, on a Release build, what only a Release build can show about the shipped UI languages.
.DESCRIPTION
  smoke-language-switch.ps1 needs a Debug build: it forces cultures through MMB_UI_LANGUAGE and drives the layout probe,
  and a Release build reads neither. This script uses only what a person has: the language picker in Settings.

  It checks that the picker lists every shipped language. Then, per language, it picks it, quits, and starts fresh, and
  checks two things: Settings reads that language, and WinUI's own control text does too (the search box's context
  menu must not read English). The second proves the .mui folder survived TrimWinUiLanguages (WinUI keeps Simplified
  Chinese in zh-CN, not zh-Hans) and that startup set the MUI language. It is checked on a fresh start because WinUI
  caches its own strings the first time it loads them: after a live switch they stay in the language they first
  loaded in until the App restarts (L8, measured).

  It backs up app-settings.json and games.json to -Out first. In the finally it restores app-settings.json
  byte-identical and fails if games.json changed. It closes the App it started with WindowPattern.Close(), with
  close-to-tray turned off first, and stops only that process id, and only if the close times out.
.PARAMETER Exe
  A Release ModManager.App.exe: a publish folder's, or the Store build's.
.PARAMETER Out
  A scratch folder for the backups.
#>
param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][string]$Out
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
. (Join-Path $PSScriptRoot 'uia-lib.ps1')
. (Join-Path $PSScriptRoot 'language-switch-lib.ps1')
Add-Type -AssemblyName System.Windows.Forms

$Exe = (Resolve-Path -LiteralPath $Exe).Path
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$failures = [System.Collections.Generic.List[string]]::new()
function Check([string]$Name, [bool]$Ok) { if ($Ok) { Write-Host "PASS $Name" } else { Write-Host "FAIL $Name"; $failures.Add($Name) } }

$shipped = @('en-US', 'de-DE', 'ru-RU', 'zh-Hans')

$backup = Join-Path $Out 'app-settings.backup.json'
$existed = Save-SettingsFile $backup
$gamesBackup = Join-Path $Out 'games.backup.json'
$gamesHash = Get-Sha256 $script:GamesPath
if ($gamesHash) { Copy-Item -LiteralPath $script:GamesPath -Destination $gamesBackup -Force }

$proc = $null
function Close-Settings($Root, [string]$Culture) {
    # Search buttons only, and never the title bar's: in English the title bar's caption button is also "Close", and
    # invoking it quits the App.
    $label = Get-ReswValue $Culture 'SettingsDialog.CloseButtonText'
    $button = Wait-For {
        $Root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.PropertyCondition]::new(
            [System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)) |
            Where-Object { $_.Current.Name -eq $label -and $_.Current.AutomationId -ne 'Close' } | Select-Object -First 1
    } 10
    if (-not $button) { throw "no '$label' button to close Settings in $Culture" }
    Invoke-Node $button
    [void](Wait-For { -not (Test-ModalOpen -Root $Root) } 10)
}

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class L8Foreground
{
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
}
'@

# WinUI's own text-box commands in English. Under any other shipped culture none of these may appear.
$englishCommands = @('Cut', 'Copy', 'Paste', 'Select All', 'Select all', 'Undo', 'Redo')

function Get-ProcessNames([int]$ProcessId) {
    # Every named element in this process's top-level windows, the context menu's popup included. Never the desktop
    # at large: another app's menus would read as ours.
    $byPid = [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $ProcessId)
    $names = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($w in [System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $byPid)) {
        foreach ($e in $w.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)) {
            if ($e.Current.Name) { [void]$names.Add($e.Current.Name) }
        }
    }
    return , $names
}

function Get-ContextMenuNames($Process, $Root) {
    # Put text in the search box and select it, so the menu offers Cut, Copy and Select all whatever the clipboard
    # holds. Open the menu from the keyboard with 626 in front, read the names it added, then close it and clear the box.
    $box = Wait-For { Find-ById (Get-Tree $Root) 'LibrarySearchBox' } 20
    if (-not $box) { throw 'LibrarySearchBox not found' }
    $Process.Refresh()
    [void][L8Foreground]::SetForegroundWindow($Process.MainWindowHandle); Wait-Idle 400
    Set-EditValue $box 'abc'; $box.SetFocus(); Wait-Idle 400
    [System.Windows.Forms.SendKeys]::SendWait('^a'); Wait-Idle 300
    $before = Get-ProcessNames $Process.Id
    [System.Windows.Forms.SendKeys]::SendWait('+{F10}')
    $added = Wait-For {
        $now = Get-ProcessNames $Process.Id
        $new = @($now | Where-Object { -not $before.Contains($_) })
        if ($new.Count -gt 0) { , $new }
    } 10
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Wait-Idle 400
    Set-EditValue $box ''; Wait-Idle 400
    return @($added)
}

function Start-Fresh {
    $psi = New-Object System.Diagnostics.ProcessStartInfo $Exe
    $psi.UseShellExecute = $false
    $psi.WorkingDirectory = Split-Path -Parent $Exe
    $p = [System.Diagnostics.Process]::Start($psi)
    $hwnd = Wait-For { $p.Refresh(); if ($p.MainWindowHandle -ne 0) { $p.MainWindowHandle } } 60
    if (-not $hwnd) { throw 'the App showed no window' }
    $r = [System.Windows.Automation.AutomationElement]::FromHandle([IntPtr]$hwnd)
    [void](Wait-For { Find-ById (Get-Tree $r) 'LibrarySearchBox' } 40)
    [void](Wait-Ready $r)
    return @{ Process = $p; Root = $r }
}

function Stop-Fresh($P) {
    if (-not $P -or $P.HasExited) { return }
    try {
        $P.Refresh()
        $w = [System.Windows.Automation.AutomationElement]::FromHandle($P.MainWindowHandle)
        $w.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    } catch { }
    if (-not $P.WaitForExit(30000)) { Stop-Process -Id $P.Id -Force }
}

try {
    $app = Start-Fresh; $proc = $app.Process; $root = $app.Root

    # Close-to-tray off, so a close closes. The settings file is restored at the end.
    Open-Settings $root
    $tray = Wait-For { Find-ById (Get-Tree $root) 'CloseToTrayCheck' } 10
    if ($tray -and (Get-ToggleState $tray) -eq 'On') { Set-Toggle $tray }

    $box = Wait-For { Find-ById (Get-Tree $root) 'SettingsLanguage' } 10
    Check 'the picker is shown in a Release build' ([bool]$box)
    $p = $box.GetCurrentPattern([System.Windows.Automation.ItemContainerPattern]::Pattern)
    foreach ($tag in $shipped) {
        $item = $p.FindItemByProperty($null, [System.Windows.Automation.AutomationElement]::AutomationIdProperty, "SettingsLanguageItem.$tag")
        Check "the picker lists $tag" ([bool]$item)
    }

    # Per language: pick it (which saves the setting and switches live), then quit and start fresh. WinUI caches its
    # own strings the first time it loads them, so only a fresh start shows which language startup gave it.
    foreach ($tag in @('zh-Hans', 'de-DE', 'ru-RU', 'en-US')) {
        if (-not (Test-ModalOpen -Root $root)) { Open-Settings $root }
        $root = Switch-Language $proc $root $tag
        Check "Settings reads $tag after the switch" ((Find-ById (Get-Tree $root) 'SettingsLanguage').Current.Name -eq
            (Get-ReswValue $tag 'SettingsLanguage.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name'))
        Close-Settings $root $tag
        Stop-Fresh $proc
        $app = Start-Fresh; $proc = $app.Process; $root = $app.Root
        $names = Get-ContextMenuNames $proc $root
        Write-Host ("  fresh start in ${tag}, context menu: " + ($names -join ' | '))
        $english = @($names | Where-Object { $englishCommands -contains $_ })
        if ($tag -eq 'en-US') { Check 'WinUI reads English on a fresh start in en-US' ($english.Count -gt 0) }
        else { Check "WinUI's own text is not English on a fresh start in $tag" ($names.Count -gt 0 -and $english.Count -eq 0) }
    }
}
catch {
    Write-Host "FAIL stopped: $($_.Exception.Message)"
    $failures.Add('stopped')
}
finally {
    Stop-Fresh $proc
    Restore-SettingsFile $backup $existed
    Check 'app-settings.json restored byte-identical' ((-not $existed) -or ((Get-Sha256 $script:SettingsPath) -eq (Get-Sha256 $backup)))
    $now = Get-Sha256 $script:GamesPath
    if ($gamesHash -and $now -ne $gamesHash) {
        Copy-Item -LiteralPath $gamesBackup -Destination $script:GamesPath -Force
        Check 'games.json unchanged' $false
    } else { Check 'games.json unchanged' $true }
}

if ($failures.Count) { Write-Host "$($failures.Count) failed"; exit 1 }
Write-Host 'all passed'
exit 0
