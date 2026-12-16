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

    -Extended adds, after the default run and before the close (the default run's checks are unchanged):
      - Step 9: in de-DE, open one game from the library (the active game's GameRow.<id>, else the first), press Refresh
        (RefreshButton, which only re-reads), and check the status line it leaves is German. Nothing else in the game view
        is pressed, apart from state chips (below), which only expand their sentence.
      - The expanded chip carry (Task 9 review item E): the subject is a chip that stays expanded across a Refresh
        (ExpandedFor keeps only a chip at least as severe as the lead); SKIP when the game has none.
      - Switches to ru-RU and zh-Hans through the picker, then Follow Windows: Settings reopens in each language, with
        one process and one tray icon; Follow Windows leaves "language": null in the file.
    Opening a game sets the active game in games.json, so with -Extended a changed games.json is expected: it is
    restored from the backup and the restore is checked, with no FAIL for the change itself. Busy (the picker while an
    operation runs) is not scripted: it needs a real operation, so it stays a manual check.

    Exit 0 pass, 1 fail, 2 refused to start.

.PARAMETER Exe
    The Debug ModManager.App.exe, built with -p:Version=<current>.

.PARAMETER Out
    A scratch folder: the walks, the backups and the layout probe's folder.

.PARAMETER Extended
    Also run the extended checks above.
#>
param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][string]$Out,
    [switch]$Extended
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
# screen. Here the Settings button's tooltip stays up after the switch's Settings round trip. It adds exactly: a Window
# Popup, a Pane PopupHost, one bare Pane (the host's own), the ToolTip, and one Text inside it with the ToolTip's name.
# The walk file is sorted, so "next to the popup" cannot be read from line order; it is counted instead, per side: drop
# each ToolTip, Window Popup and Pane PopupHost line, then one bare Pane per PopupHost and one Text per ToolTip of the
# same name. Every other line stays strict: a missing or extra bare Pane, or a real label that shares a tooltip's name,
# still shows as a difference. Only lines with no AutomationId, value or help text are ever dropped.
function Get-Fields([string]$Line) { return ,($Line.Split("`t")) }

function Remove-TooltipLines([string[]]$Lines) {
    $plain = { param($f) -not $f[1] -and -not (($f | Select-Object -Skip 3) -join '') }
    $hosts = 0; $tipText = @{}
    foreach ($l in $Lines) {
        $f = Get-Fields $l
        if ($f.Count -lt 3 -or -not (& $plain $f)) { continue }
        if ($f[0] -eq 'Pane' -and $f[2] -eq 'PopupHost') { $hosts++ }
        if ($f[0] -eq 'ToolTip') { $tipText[$f[2]] = 1 + [int]$tipText[$f[2]] }
    }
    foreach ($l in $Lines) {
        $f = Get-Fields $l
        if ($f.Count -lt 3 -or -not (& $plain $f)) { $l; continue }
        if ($f[0] -eq 'ToolTip') { continue }
        if ($f[0] -eq 'Window' -and $f[2] -eq 'Popup') { continue }
        if ($f[0] -eq 'Pane' -and $f[2] -eq 'PopupHost') { continue }
        if ($f[0] -eq 'Pane' -and -not $f[2] -and $hosts -gt 0) { $hosts--; continue }
        if ($f[0] -eq 'Text' -and [int]$tipText[$f[2]] -gt 0) { $tipText[$f[2]]--; continue }
        $l
    }
}

function Same-Walk([string]$A, [string]$B) {
    $same = $true
    foreach ($s in 'MainWindow', 'LibraryView') {
        $left = @(Remove-TooltipLines @(Read-Walk $A $s))
        $right = @(Remove-TooltipLines @(Read-Walk $B $s))
        $diff = Compare-Object $left $right
        if ($diff) {
            $same = $false
            $diff | ForEach-Object { "$($_.SideIndicator) $($_.InputObject)" } |
                Set-Content -LiteralPath (Join-Path $Out "diff-$A-$B-$s.txt") -Encoding UTF8
        }
    }
    return $same
}

function Assert-AfterSwitch($App, [int]$ProcessId, [string]$Tag) {
    Check "one process after the switch to $Tag" (@(Get-Process ModManager.App).Count -eq 1)
    Check "one tray icon after the switch to $Tag" ([bool](Wait-For { (Get-TrayWindowCount $ProcessId) -eq 1 } 5))
    $name = (Find-ById (Get-Tree $App.Root) 'SettingsLanguage').Current.Name
    Check "Settings reads $Tag" ($name -eq (Get-ReswValue $Tag 'SettingsLanguage.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name'))
}

function Invoke-RefreshForStatus($App) {
    # Put the probe's marker line up (it holds 9001), press Refresh, and return the line that replaces the marker once it
    # has held still for 2 seconds; $null when nothing replaces it within 60 seconds.
    Send-ProbeAction $Out 'status'
    if (-not (Wait-For { "$(Get-Text (Find-ById (Get-Tree $App.Root) 'AppStatusText'))".Contains('9001') } 10)) { return $null }
    Invoke-Node (Find-ById (Get-Tree $App.Root) 'RefreshButton')
    $end = (Get-Date).AddSeconds(60); $last = $null; $since = Get-Date
    while ((Get-Date) -lt $end) {
        $now = Get-Text (Find-ById (Get-Tree $App.Root) 'AppStatusText')
        if ($now -ne $last) { $last = $now; $since = Get-Date }
        elseif ($now -and -not $now.Contains('9001') -and ((Get-Date) - $since).TotalSeconds -ge 2) { return $now }
        Start-Sleep -Milliseconds 400
    }
    return $null
}

function Invoke-Extended($App, [int]$ProcessId) {
    Write-Host '-- extended'
    # Close-to-tray on, so every switch below can be checked for exactly one icon. Close-App turns it off again.
    Open-Settings $App.Root
    $tray = Find-ById (Get-Tree $App.Root) 'CloseToTrayCheck'
    if ((Get-ToggleState $tray) -ne 'On') { Set-Toggle $tray }
    [void](Wait-For { (Get-TrayWindowCount $ProcessId) -eq 1 } 5)
    $App.Root = Switch-Language $App.Process $App.Root 'de-DE'
    Assert-AfterSwitch $App $ProcessId 'de-DE'
    Close-Modal $App.Root

    # Step 9: open one game, read-only. The active game when it has a row (so the active game does not move), else the first.
    $active = $null
    try { $active = (Get-Content -LiteralPath $script:GamesPath -Raw -Encoding UTF8 | ConvertFrom-Json).activeGameId } catch {}
    $rows = @(Find-AllByIdPrefix (Get-Tree $App.Root) 'GameRow.')
    $row = $rows | Where-Object { $active -and $_.Current.AutomationId -eq "GameRow.$active" } | Select-Object -First 1
    if (-not $row) { $row = $rows | Select-Object -First 1 }
    if (-not $row) { Write-Host 'SKIP Step 9 and the chip carry: the library shows no managed game'; $opened = $false }
    else {
        Write-Host "opening $($row.Current.AutomationId)"
        Invoke-Node $row
        $opened = [bool](Wait-For { (Test-Visible (Find-ById (Get-Tree $App.Root) 'RefreshButton')).Visible } 30)
        Check 'a game opens from the library' $opened
    }
    $chipId = $null
    if ($opened) {
        [void](Wait-Ready $App.Root)
        $modal = Test-ModalOpen -Root $App.Root
        if ($modal) { Check "no dialog over the game view (found '$modal')" $false; Close-Modal $App.Root }

        # Refresh always sets the status line (ReloadModsAsync: UpdateStatus, or the detected-count line), but often to the
        # same text the game's open already set, so a "did it change" wait saw nothing (extended run 1). The probe's
        # marker line goes up first; the line Refresh leaves is whatever replaces it.
        $after = Invoke-RefreshForStatus $App
        Write-Host "status after Refresh: $after"
        if (-not $after) { Check 'Refresh replaces the status line' $false }
        else {
            $lang = Test-StatusLanguage $after 'de-DE'
            Write-Host "  German keys: $($lang.InCulture -join ', '); English keys: $($lang.InEnglish -join ', ')"
            Check 'the status line after Refresh reads German' ($lang.InCulture.Count -gt 0 -and $lang.InEnglish.Count -eq 0)
        }

        # Item E. A carried expansion follows the same rule as any rebuild of the same game (GameStateStrip.ExpandedFor,
        # in Core under test): a chip stays expanded only while it is at least as severe as the lead. So the subject is a
        # chip that survives a Refresh (a same-game rebuild); a chip milder than the lead goes back to the lead on Refresh
        # too, and expecting it to survive a switch was the script's mistake (extended run 1: patch-day, a Warning).
        $chips = @(Find-AllByIdPrefix (Get-Tree $App.Root) 'StateChip.' | ForEach-Object { $_.Current.AutomationId })
        $lead = Get-ExpandedChipId $App.Root
        Write-Host "chips: $($chips -join ', '); expanded on open: $lead"
        if ($chips.Count -lt 2) { Write-Host "SKIP the expanded chip carry: this game shows $($chips.Count) state chip(s), and it needs 2 or more" }
        else {
            foreach ($id in ($chips | Where-Object { $_ -ne $lead })) {
                $node = Find-ById (Get-Tree $App.Root) $id
                if (-not $node) { continue }
                Invoke-Node $node
                if (-not (Wait-For { (Get-ExpandedChipId $App.Root) -eq $id } 5)) { Check "the chip $id expands" $false; continue }
                [void](Invoke-RefreshForStatus $App)
                $kept = Get-ExpandedChipId $App.Root
                if ($kept -eq $id) { $chipId = $id; Write-Host "chip $id stays expanded across a Refresh: it is the subject"; break }
                Write-Host "chip $id gave way to $kept on a Refresh (milder than the lead); trying the next"
            }
            if (-not $chipId) { Write-Host "SKIP the expanded chip carry: every chip but the lead ($lead) is milder than it, so any rebuild, a switch included, shows the lead" }
        }
    }

    # ru-RU from wherever the window is: the game view when a game opened, so the view and the chip ride the switch.
    Open-Settings $App.Root
    $App.Root = Switch-Language $App.Process $App.Root 'ru-RU'
    Assert-AfterSwitch $App $ProcessId 'ru-RU'
    Close-Modal $App.Root
    if ($opened) { Check 'the game view is carried' ([bool](Wait-For { (Test-Visible (Find-ById (Get-Tree $App.Root) 'RefreshButton')).Visible } 10)) }
    if ($chipId) { Check "the expanded chip $chipId is carried" ([bool](Wait-For { (Get-ExpandedChipId $App.Root) -eq $chipId } 10)) }

    Open-Settings $App.Root
    $App.Root = Switch-Language $App.Process $App.Root 'zh-Hans'
    Assert-AfterSwitch $App $ProcessId 'zh-Hans'

    # Follow Windows: a switch when Windows resolves to another language than zh-Hans, else WriteOnly (no new window).
    $expected = Resolve-WindowsLanguage (Get-TableCultures (Split-Path -Parent $Exe))
    Write-Host "Follow Windows resolves to $expected"
    if ($expected -eq 'zh-Hans') {
        $hwnd = $App.Process.MainWindowHandle
        Select-Language $App.Root 'follow-windows'
        Start-Sleep -Seconds 2
        $App.Process.Refresh()
        Check 'Follow Windows on a Windows in Chinese keeps the window (WriteOnly)' ($App.Process.MainWindowHandle -eq $hwnd -and [bool](Test-ModalOpen -Root $App.Root))
    }
    else {
        $App.Root = Switch-Language $App.Process $App.Root 'follow-windows'
        Assert-AfterSwitch $App $ProcessId $expected
    }
    $json = Get-Content -LiteralPath $script:SettingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
    Check 'Follow Windows writes "language": null' (($json.PSObject.Properties.Name -contains 'language') -and $null -eq $json.language)
    Close-Modal $App.Root
    if ($opened) { Invoke-Node (Find-ById (Get-Tree $App.Root) 'HomeButton'); [void](Wait-For { Find-ById (Get-Tree $App.Root) 'LibrarySearchBox' } 10) }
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
    # Settings reopens on the Language row with the picker focused (final review I1). The focus can land a beat after the
    # dialog opens, so poll briefly.
    Check 'the reopened Settings focuses the language picker' ([bool](Wait-For { Test-LanguagePickerFocused $app.Root } 5))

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

    if ($Extended) { Invoke-Extended $app $pid0 }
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
                # With -Extended, opening a game sets the active game: a change is expected, and only its restore counts.
                if ($Extended -and $now -ne $gamesHash) { Write-Host 'NOTE games.json changed (a game was opened, as -Extended does); restoring it from the backup' }
                else { Check 'games.json unchanged' ($now -eq $gamesHash) }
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
