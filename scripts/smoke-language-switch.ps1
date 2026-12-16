<#
.SYNOPSIS
    L8a live check: switch the language with the App running, and compare the result with a fresh launch.

.DESCRIPTION
    Writes a fresh en-US and de-DE walk (MainWindow, LibraryView), then one run that switches en-US to de-DE to en-US with
    close-to-tray on. It checks one process, one tray icon, kept bounds, Settings reopened in the new language, the
    status line recomposed, close-to-tray off and on with no second icon, a second launch reaching the running instance,
    and that the switched walks equal the fresh ones (the status line is the one line allowed to differ).

    Safety. It refuses to start (exit 2) when ModManager.App is already running, and never closes or stops that App.
    It backs up app-settings.json and games.json to -Out before the first launch. In the finally it restores
    app-settings.json byte-identical, and checks games.json: a changed games.json is a FAIL line, and only then is it
    restored from the backup. It closes each App it started with WindowPattern.Close(), with close-to-tray turned off
    first so the close closes; only when that close times out does it stop the process id it started, and nothing else.

    Exit 0 pass, 1 fail, 2 refused to start.

.PARAMETER Exe
    The Debug ModManager.App.exe, built with -p:Version=<current>.

.PARAMETER Out
    A scratch folder: the walks, the backups and the layout probe's folder.
#>
param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][string]$Out
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/uia-lib.ps1"
. "$PSScriptRoot/language-switch-lib.ps1"

if (@(Get-Process ModManager.App -ErrorAction SilentlyContinue).Count -gt 0) { Write-Host 'Close 626 first.'; exit 2 }
$Exe = (Resolve-Path -LiteralPath $Exe).Path
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Out = (Resolve-Path -LiteralPath $Out).Path
$failures = [System.Collections.Generic.List[string]]::new()
function Check([string]$Name, [bool]$Ok) { if ($Ok) { Write-Host "PASS $Name" } else { Write-Host "FAIL $Name"; $failures.Add($Name) } }

$backup = Join-Path $Out 'app-settings.backup.json'
$existed = Save-SettingsFile $backup
$settingsHash = Get-Sha256 $script:SettingsPath
$gamesBackup = Join-Path $Out 'games.backup.json'
$gamesHash = Get-Sha256 $script:GamesPath
if ($gamesHash) { Copy-Item -LiteralPath $script:GamesPath -Destination $gamesBackup -Force }

# Every process this script started. Only these are ever closed, and only these are ever stopped.
$script:Started = [System.Collections.Generic.List[System.Diagnostics.Process]]::new()

function Start-App([string]$Culture) {
    $psi = New-Object System.Diagnostics.ProcessStartInfo $Exe
    $psi.UseShellExecute = $false
    $psi.WorkingDirectory = Split-Path -Parent $Exe
    if ($Culture) { $psi.Environment['MMB_UI_LANGUAGE'] = $Culture }
    $psi.Environment['MMB_LAYOUT_PROBE'] = $Out
    $p = [System.Diagnostics.Process]::Start($psi)
    $script:Started.Add($p)
    $hwnd = Wait-For { $p.Refresh(); if ($p.MainWindowHandle -ne 0) { $p.MainWindowHandle } } 60
    if (-not $hwnd) { throw 'the App showed no window' }
    $root = [System.Windows.Automation.AutomationElement]::FromHandle([IntPtr]$hwnd)
    [void](Wait-For { Find-ById (Get-Tree $root) 'LibrarySearchBox' } 40)
    [void](Wait-Ready $root)
    return @{ Process = $p; Root = $root }
}

function Close-Modal($Root) {
    if (Test-ModalOpen -Root $Root) { Send-ProbeAction $Out 'close'; [void](Wait-For { -not (Test-ModalOpen -Root $Root) } 10) }
}

function Set-CloseToTrayOff($Root) {
    # So WindowPattern.Close() closes rather than hides. The settings file is restored at the end.
    Close-Modal $Root
    Open-Settings $Root
    $tray = Wait-For { Find-ById (Get-Tree $Root) 'CloseToTrayCheck' } 10
    if ($tray -and (Get-ToggleState $tray) -eq 'On') { Set-Toggle $tray }
    Close-Modal $Root
}

function Stop-Started([System.Diagnostics.Process]$P, [int]$WaitMs = 30000) {
    # Close through the window first; stop the process only when the close times out, and only this process id.
    if ($P.HasExited) { return }
    try {
        $P.Refresh()
        if ($P.MainWindowHandle -ne 0) {
            [System.Windows.Automation.AutomationElement]::FromHandle($P.MainWindowHandle).GetCurrentPattern(
                [System.Windows.Automation.WindowPattern]::Pattern).Close()
        }
    } catch { Write-Host "Close on pid $($P.Id) failed: $($_.Exception.Message)" }
    if (-not $P.WaitForExit($WaitMs)) {
        Write-Host "The App this script started (pid $($P.Id)) did not exit after Close; stopping that process id."
        Stop-Process -Id $P.Id -Force -ErrorAction SilentlyContinue
        [void]$P.WaitForExit(10000)
    }
}

function Close-App($App) {
    try { Set-CloseToTrayOff $App.Root } catch { Write-Host "Could not turn close-to-tray off: $($_.Exception.Message)" }
    $App.Root.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    if (-not $App.Process.WaitForExit(30000)) {
        $failures.Add("the App (pid $($App.Process.Id)) did not exit after Close")
        Write-Host "FAIL the App (pid $($App.Process.Id)) did not exit after Close"
        Stop-Started $App.Process 0
    }
}

function Walk([string]$Name, $Root) {
    # The status line is the one line allowed to differ: record what it read, so the compare can drop it from each side.
    $status = Get-Text (Find-ById (Get-Tree $Root) 'AppStatusText')
    [System.IO.File]::WriteAllText((Join-Path $Out "$Name-status.txt"), [string]$status, (New-Object System.Text.UTF8Encoding($false)))
    foreach ($s in 'MainWindow', 'LibraryView') {
        & pwsh -NoProfile -File "$PSScriptRoot/walk-surface-text.ps1" -Surface $s -Out (Join-Path $Out "$Name-$s.txt")
        if ($LASTEXITCODE -ne 0) { throw "the $s walk for $Name failed (exit $LASTEXITCODE)" }
    }
}

function Read-Walk([string]$Name, [string]$Surface) {
    $status = Get-Content -LiteralPath (Join-Path $Out "$Name-status.txt") -Raw
    Get-Content -LiteralPath (Join-Path $Out "$Name-$Surface.txt") -Encoding UTF8 |
        Where-Object { -not $status -or -not $_.Contains($status) }
}

# The walk's known limit (walk-surface-text.ps1): a window walk reads whatever tooltip the last pressed control left on
# screen. Here the Settings button's tooltip stays up after the switch's Settings round trip, as a bare Pane, a Pane
# PopupHost, a Window Popup, the ToolTip and the Text inside it. Those lines, and only those, are dropped from both sides.
# A Text line is dropped only when a ToolTip line on either side carries the same name. Every other line stays strict.
function Get-Fields([string]$Line) { return ,($Line.Split("`t")) }

function Test-TooltipLine([string]$Line, [string[]]$TipNames) {
    $f = Get-Fields $Line
    if ($f.Count -lt 3) { return $false }
    $rest = ($f | Select-Object -Skip 3) -join ''
    if ($f[1] -or $rest) { return $false }   # an AutomationId, a value or help text: a real control
    switch ($f[0]) {
        'ToolTip' { return $true }
        'Window'  { return $f[2] -eq 'Popup' }
        'Pane'    { return $f[2] -eq 'PopupHost' -or -not $f[2] }
        'Text'    { return $TipNames -contains $f[2] }
    }
    return $false
}

function Same-Walk([string]$A, [string]$B) {
    $same = $true
    foreach ($s in 'MainWindow', 'LibraryView') {
        $left = @(Read-Walk $A $s); $right = @(Read-Walk $B $s)
        $tips = @(@($left) + @($right) | Where-Object { (Get-Fields $_)[0] -eq 'ToolTip' } | ForEach-Object { (Get-Fields $_)[2] })
        $left = @($left | Where-Object { -not (Test-TooltipLine $_ $tips) })
        $right = @($right | Where-Object { -not (Test-TooltipLine $_ $tips) })
        $diff = Compare-Object $left $right
        if ($diff) {
            $same = $false
            $diff | ForEach-Object { "$($_.SideIndicator) $($_.InputObject)" } |
                Set-Content -LiteralPath (Join-Path $Out "diff-$A-$B-$s.txt") -Encoding UTF8
        }
    }
    return $same
}

try {
    foreach ($c in 'de-DE', 'en-US') { $app = Start-App $c; Walk "fresh-$c" $app.Root; Close-App $app }

    $app = Start-App 'en-US'
    $pid0 = $app.Process.Id
    Open-Settings $app.Root
    $tray = Find-ById (Get-Tree $app.Root) 'CloseToTrayCheck'
    if ((Get-ToggleState $tray) -ne 'On') { Set-Toggle $tray }
    Check 'one tray icon before the switch' ([bool](Wait-For { (Get-TrayWindowCount $pid0) -eq 1 } 5))
    Close-Modal $app.Root

    Send-ProbeAction $Out 'status'
    $enStatus = [string]::Format((Get-ReswValue 'en-US' 'MainVm_EnabledCount'), 9001, 9002)
    Check 'status set in English' ([bool](Wait-For { (Get-Text (Find-ById (Get-Tree $app.Root) 'AppStatusText')) -eq $enStatus } 10))
    $bounds = $app.Root.Current.BoundingRectangle

    Open-Settings $app.Root
    $app.Root = Switch-Language $app.Process $app.Root 'de-DE'
    $deStatus = [string]::Format((Get-ReswValue 'de-DE' 'MainVm_EnabledCount'), 9001, 9002)
    Check 'one process after the switch' (@(Get-Process ModManager.App).Count -eq 1)
    Check 'one tray icon after the switch' ((Get-TrayWindowCount $pid0) -eq 1)
    $nb = $app.Root.Current.BoundingRectangle
    Check 'bounds kept' ([math]::Abs($nb.X - $bounds.X) -le 1 -and [math]::Abs($nb.Y - $bounds.Y) -le 1 -and
                         [math]::Abs($nb.Width - $bounds.Width) -le 1 -and [math]::Abs($nb.Height - $bounds.Height) -le 1)
    Check 'Settings reads German' ((Find-ById (Get-Tree $app.Root) 'SettingsLanguage').Current.Name -eq
        (Get-ReswValue 'de-DE' 'SettingsLanguage.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name'))

    # Close-to-tray off then on, on the new window: no second icon (a CloseToTrayChanged handler left on window 1 would add one).
    $tray = Find-ById (Get-Tree $app.Root) 'CloseToTrayCheck'
    Set-Toggle $tray; Check 'no tray icon with close-to-tray off' ([bool](Wait-For { (Get-TrayWindowCount $pid0) -eq 0 } 5))
    Set-Toggle $tray; Check 'one tray icon with close-to-tray on again' ([bool](Wait-For { (Get-TrayWindowCount $pid0) -eq 1 } 5))
    Close-Modal $app.Root
    Check 'the status line reads German' ((Get-Text (Find-ById (Get-Tree $app.Root) 'AppStatusText')) -eq $deStatus)

    # A second launch finds the running instance through the key window 2 holds.
    $second = Start-Process -FilePath $Exe -PassThru
    $script:Started.Add($second)
    Check 'a second launch exits' ($second.WaitForExit(15000))
    Check 'one process after a second launch' (@(Get-Process ModManager.App).Count -eq 1)
    # A second launch that did not redirect is a whole 626 with close-to-tray on (the shared setting), so its Close hides:
    # wait briefly, then stop that process id.
    if (-not $second.HasExited) { Stop-Started $second 5000 }

    Walk 'switched-de-DE' $app.Root
    Check 'German walks match a fresh German launch' (Same-Walk 'fresh-de-DE' 'switched-de-DE')

    Open-Settings $app.Root
    $app.Root = Switch-Language $app.Process $app.Root 'en-US'
    $tray = Find-ById (Get-Tree $app.Root) 'CloseToTrayCheck'
    if ((Get-ToggleState $tray) -eq 'On') { Set-Toggle $tray }   # off, so WindowPattern.Close() closes rather than hides
    Close-Modal $app.Root
    Walk 'switched-en-US' $app.Root
    Check 'English walks match a fresh English launch' (Same-Walk 'fresh-en-US' 'switched-en-US')
    Close-App $app
}
catch { $failures.Add("stopped: $($_.Exception.Message)"); Write-Host "FAIL stopped: $($_.Exception.Message)" }
finally {
    try {
        foreach ($p in $script:Started) {
            try {
                if ($p.HasExited) { continue }
                Write-Host "Closing the App this script started (pid $($p.Id))."
                try {
                    $p.Refresh()
                    if ($p.MainWindowHandle -ne 0) { Set-CloseToTrayOff ([System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)) }
                } catch { Write-Host "Could not turn close-to-tray off: $($_.Exception.Message)" }
                Stop-Started $p
            } catch { Write-Host "Could not close pid $($p.Id): $($_.Exception.Message)" }
        }
    }
    finally {
        $restoreSettings = if ($existed) { "Copy-Item -LiteralPath '$backup' -Destination '$($script:SettingsPath)' -Force" }
                           else { "Remove-Item -LiteralPath '$($script:SettingsPath)'" }
        $restoreGames = "Copy-Item -LiteralPath '$gamesBackup' -Destination '$($script:GamesPath)' -Force"
        if (@(Get-Process ModManager.App -ErrorAction SilentlyContinue).Count -eq 0) {
            try {
                Restore-SettingsFile $backup $existed
                Check 'app-settings.json restored byte-identical' ((Get-Sha256 $script:SettingsPath) -eq $settingsHash)
            } catch { Check 'app-settings.json restored byte-identical' $false; Write-Host "Restore it by hand: $restoreSettings" }
            try {
                $now = Get-Sha256 $script:GamesPath
                Check 'games.json unchanged' ($now -eq $gamesHash)
                if ($now -ne $gamesHash -and $gamesHash) {
                    $tmp = "$($script:GamesPath).l8a-tmp"
                    Copy-Item -LiteralPath $gamesBackup -Destination $tmp -Force
                    Move-Item -LiteralPath $tmp -Destination $script:GamesPath -Force
                    Check 'games.json restored from the backup' ((Get-Sha256 $script:GamesPath) -eq $gamesHash)
                }
            } catch { Check 'games.json restored from the backup' $false; Write-Host "Restore it by hand: $restoreGames" }
        }
        else {
            Write-Host 'FAIL an App is still running; settings and games.json not restored. Close it, then run:'
            Write-Host "  $restoreSettings"
            if ($gamesHash) { Write-Host "  if games.json changed: $restoreGames" }
            $failures.Add('restore skipped')
        }
    }
}
if ($failures.Count -gt 0) { exit 1 }
Write-Host 'OK'; exit 0
