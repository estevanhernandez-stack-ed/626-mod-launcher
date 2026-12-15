<#
.SYNOPSIS
    L7's layout harness: measure every surface the app can open read-only, in each culture and window size.

.DESCRIPTION
    Spec: docs/superpowers/specs/2026-12-15-l7-layout-in-every-language-design.md ("The harness").

    For each culture the harness starts the Debug App with MMB_UI_LANGUAGE (the culture) and MMB_LAYOUT_PROBE (the -Out
    folder) set on that process only. It checks the culture took, then for each size resizes the window and, per
    measurable surface: opens it by AutomationId, asks the probe for a report (<Out>/<culture>/<surface>.<size>.json),
    scrolls every vertically scrollable container inside the surface a viewport at a time and asks the probe to append
    each step, then closes the surface. The app is closed with WindowPattern.Close() in a finally. Then
    `L10n layout-check --in <Out>` compares every report with the baseline.

    Measurable surfaces come from scripts/walk-surfaces.psd1: kinds settings, dialog, overlay and window, plus entries
    with LayoutOpen. Every other surface goes to <Out>/unmeasured.txt with its reason, so absence is said out loud.

    No keyboard, no focus. The harness never sends a keystroke and never brings a window to the front, so a person can
    keep working while it runs. A ContentDialog closes through the probe's close action (it calls Hide()); an overlay
    closes by its CloseId. A native file picker is a failure: the harness closes it through UIA and fails the run.

    Language-free: nothing is matched by a title or a button name. Dialog titles appear only in the log.

    The active game. Opening a game (GameRow.<id>) writes it as the active game in games.json. The default game is the
    active game, so opening it writes the same value. With -GameId naming another game, the harness opens the original
    game again at the end. It reads games.json (never writes it) at the start and the end, and fails when the active game
    moved.

    Exit 0: clean. Exit 1: a failure or a new finding. Exit 2: refused to start (626 already running, bad arguments).

.PARAMETER Cultures
    Culture tags. Default en-US, de-DE, ru-RU, zh-Hans.

.PARAMETER Sizes
    Window sizes in DIPs, WIDTHxHEIGHT. Default 1280x800 and 1024x700.

.PARAMETER GameId
    The game whose mod view the game-view surfaces are measured in. Default: the active game in games.json, else the
    first game in the library list.

.PARAMETER Exe
    The App to start. Default: the local Debug x64 build.

.PARAMETER Out
    The folder for reports, run.txt and unmeasured.txt.
#>
[CmdletBinding()]
param(
    [string[]]$Cultures = @('en-US', 'de-DE', 'ru-RU', 'zh-Hans'),
    [string[]]$Sizes = @('1280x800', '1024x700'),
    [string]$GameId,
    [string]$Exe,
    [Parameter(Mandatory)][string]$Out,
    # Leaves MMB_LAYOUT_PROBE unset, to prove the timeout path: every surface must fail with "no report".
    [Parameter(DontShow)][switch]$NoProbe
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot

# Refuse before anything else. The harness never closes an app it did not start.
if (@(Get-Process ModManager.App -ErrorAction SilentlyContinue).Count -gt 0) {
    Write-Host 'Close 626 first.'
    exit 2
}

. (Join-Path $PSScriptRoot 'uia-lib.ps1')
if (-not ('LayoutDpi' -as [type])) {
    Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class LayoutDpi {
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr hwnd);
}
'@
}

# pwsh -File passes "a,b" as one string: split every item on commas.
$Cultures = @($Cultures | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
$Sizes = @($Sizes | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
$parsedSizes = @()
foreach ($s in $Sizes) {
    if ($s -notmatch '^(\d+)x(\d+)$') { Write-Host "Bad size '$s': use WIDTHxHEIGHT, for example 1280x800."; exit 2 }
    $parsedSizes += [pscustomobject]@{ Text = $s; W = [int]$Matches[1]; H = [int]$Matches[2] }
}
$cultureNames = @{}
foreach ($c in $Cultures) {
    # The probe names its folder after CultureInfo.CurrentUICulture.Name, which the override sets from this tag.
    try { $cultureNames[$c] = [System.Globalization.CultureInfo]::GetCultureInfo($c, $true).Name }
    catch { Write-Host "Unknown culture '$c'."; exit 2 }
}

if (-not $Exe) { $Exe = Join-Path $repo 'src/ModManager.App/bin/x64/Debug/net10.0-windows10.0.19041.0/ModManager.App.exe' }
if (-not (Test-Path $Exe)) { Write-Host "No App at $Exe. Build it first."; exit 2 }
$Exe = (Resolve-Path $Exe).Path
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Out = (Resolve-Path $Out).Path

# ---------- the surface table ----------

$table = Import-PowerShellDataFile (Join-Path $PSScriptRoot 'walk-surfaces.psd1')
$measurable = New-Object System.Collections.Generic.List[object]
$unmeasured = New-Object System.Collections.Generic.List[string]
# Settings first, then windows and overlays, then the other dialogs: the order a -NoProbe run reaches them.
$kindOrder = @{ settings = 0; window = 1; overlay = 2; dialog = 3 }
foreach ($name in ([string[]]@($table.Keys) | Sort-Object -Culture ([System.Globalization.CultureInfo]::InvariantCulture))) {
    $spec = $table[$name]
    if ($spec.Kind -in @('settings', 'dialog', 'overlay', 'window')) {
        $needs = if ($spec.LayoutNeeds) { $spec.LayoutNeeds } else { $spec.Needs }
        $opener = switch ($spec.Kind) { 'settings' { 'SettingsButton' } 'window' { $null } default { $spec.Opener } }
        $measurable.Add([pscustomobject]@{ Name = $name; Kind = $spec.Kind; Needs = $needs; Opener = $opener
                                           Ready = $spec.Ready; CloseId = $spec.CloseId })
    }
    elseif ($spec.LayoutOpen) {
        $measurable.Add([pscustomobject]@{ Name = $name; Kind = 'dialog'; Needs = $spec.LayoutOpen.Needs
                                           Opener = $spec.LayoutOpen.Opener; Ready = $null; CloseId = $null })
    }
    else {
        $unmeasured.Add("$name`t$($spec.Kind)`t$($spec.Reason)")
    }
}
$measurable = @($measurable | Sort-Object { $kindOrder[$_.Kind] }, Name)
foreach ($m in $measurable) {
    if ($m.Needs -notin @('library', 'game-view')) { Write-Host "Surface $($m.Name) needs '$($m.Needs)', which the harness cannot reach."; exit 2 }
}
[System.IO.File]::WriteAllText((Join-Path $Out 'unmeasured.txt'), (($unmeasured -join "`n") + "`n"),
    (New-Object System.Text.UTF8Encoding($false)))

# The en-US value of SettingsButton's name, read from the table so no English sits in this script.
$enTable = [xml](Get-Content -Raw -Encoding UTF8 (Join-Path $repo 'src/ModManager.App/Strings/en-US/Resources.resw'))
$settingsKey = 'SettingsButton.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name'
$enSettingsName = ($enTable.root.data | Where-Object { $_.name -eq $settingsKey } | Select-Object -First 1).value
if (-not $enSettingsName) { Write-Host "The en-US table has no $settingsKey."; exit 2 }

# The active game, read only. Never written by this script.
$gamesFile = Join-Path $env:APPDATA 'ModManagerBuilder/games.json'
function Read-ActiveGame {
    if (-not (Test-Path -LiteralPath $gamesFile)) { return $null }
    return (Get-Content -LiteralPath $gamesFile -Raw -Encoding UTF8 | ConvertFrom-Json).activeGameId
}
$startActive = Read-ActiveGame
Write-Host "activeGameId at start: '$startActive'"

# ---------- helpers ----------

$script:Failures = New-Object System.Collections.Generic.List[string]
$script:RunLines = New-Object System.Collections.Generic.List[string]
$script:PickerSeen = $false
function Fail([string]$Line) { $script:Failures.Add($Line); Write-Host "FAIL: $Line" }
function Log([string]$Line) { Write-Host $Line }

function Wait-Until {
    param([scriptblock]$Test, [int]$TimeoutSec = 10, [int]$PollMs = 300)
    $deadline = [datetime]::UtcNow.AddSeconds($TimeoutSec)
    while ([datetime]::UtcNow -lt $deadline) {
        $v = & $Test
        if ($v) { return $v }
        Start-Sleep -Milliseconds $PollMs
    }
    return $null
}

function Get-ModalElement {
    # The element Test-ModalOpen names. A ContentDialog surfaces as two windows (the smoke layer, then the dialog), so
    # the LAST one is the dialog.
    param($Root)
    $hit = $null
    foreach ($e in (Get-Tree $Root)) {
        try {
            $ct = $e.Current.ControlType.ProgrammaticName
            if ($ct -match 'ControlType\.(Window|Dialog)$' -and $e.Current.Name -and $e.Current.Name -ne $Root.Current.Name `
                -and -not $e.Current.IsOffscreen -and -not (Test-TooltipOnly $e)) { $hit = $e }
        } catch {}
    }
    return $hit
}

function Get-ModalNames {
    # For the log only: every on-screen window's name and class.
    param($Root)
    $names = @()
    foreach ($e in (Get-Tree $Root)) {
        try {
            if ($e.Current.ControlType.ProgrammaticName -match 'ControlType\.(Window|Dialog)$' -and -not $e.Current.IsOffscreen) {
                $names += "'$($e.Current.Name)' ($($e.Current.ClassName))"
            }
        } catch {}
    }
    return ($names -join ', ')
}

function Send-Request {
    # Atomic: a temp file in the same folder, then a rename. The temp name is not *.json, so layout-check never reads it.
    param([System.Collections.IDictionary]$Body)
    $tmp = Join-Path $Out 'request.tmp'
    [System.IO.File]::WriteAllText($tmp, ($Body | ConvertTo-Json -Compress), (New-Object System.Text.UTF8Encoding($false)))
    Move-Item -LiteralPath $tmp -Destination (Join-Path $Out 'request.json') -Force
}

function Close-Modal {
    # No keystroke. A native picker is closed through UIA and fails the run; a ContentDialog is hidden by the probe.
    param($Root)
    if (-not (Test-ModalOpen -Root $Root)) { return }
    $el = Get-ModalElement $Root
    $native = $false
    if ($el) { try { $native = $el.Current.ClassName -eq '#32770' } catch {} }
    if ($native) {
        $script:PickerSeen = $true
        Fail "a native picker was open: $(Get-ModalNames $Root)"
        try { $el.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() } catch { Fail "closing the picker failed: $($_.Exception.Message)" }
    }
    else {
        Send-Request ([ordered]@{ action = 'close' })
    }
    if (-not (Wait-Until { -not (Test-ModalOpen -Root $Root) } 10 400)) {
        Remove-Item -LiteralPath (Join-Path $Out 'request.json') -Force -ErrorAction SilentlyContinue
        throw "a modal did not close: $(Get-ModalNames $Root)"
    }
}

function Get-FirstGameId {
    # The library list's first game in SOURCE order (Get-ItemsInOrder), never the first one rendered.
    param($Root)
    $tree = Get-Tree $Root
    $any = $tree | Where-Object { try { $_.Current.AutomationId -like 'GameRow.*' } catch { $false } } | Select-Object -First 1
    if ($null -eq $any) { return $null }
    for ($p = $script:Walker.GetParent($any); $null -ne $p; $p = $script:Walker.GetParent($p)) {
        $icp = $null
        if (-not $p.TryGetCurrentPattern([System.Windows.Automation.ItemContainerPattern]::Pattern, [ref]$icp)) { continue }
        foreach ($item in (Get-ItemsInOrder $p 200)) {
            foreach ($x in (@($item) + @(Get-Tree $item -MaxDepth 3 -Budget 50))) {
                $aid = ''; try { $aid = $x.Current.AutomationId } catch {}
                if ($aid -like 'GameRow.*') { $script:GamePickedBy = 'Get-ItemsInOrder'; return $aid.Substring(8) }
            }
        }
        break
    }
    # No container with ItemContainerPattern: the library's ItemsControl does not virtualize, so tree order is source order.
    $script:GamePickedBy = 'tree order (no ItemContainerPattern above the rows)'
    return $any.Current.AutomationId.Substring(8)
}

function Enter-GameView {
    param($Root, [string]$Id)
    $row = Find-ById (Get-Tree $Root) ('GameRow.' + $Id)
    if ($null -eq $row) { throw "GameRow.$Id not found on the library" }
    Invoke-Node $row
    if (-not (Wait-Until { Find-ById (Get-Tree $Root) 'HomeButton' } 20 500)) { throw "the game view for $Id did not open (no HomeButton)" }
    [void](Wait-Ready $Root -TimeoutSec 20)
    if (Test-ModalOpen -Root $Root) { throw "a modal opened with the game view: $(Get-ModalNames $Root)" }
}

function Exit-GameView {
    param($Root)
    $homeBtn = Find-ById (Get-Tree $Root) 'HomeButton'
    if ($null -eq $homeBtn) { return }
    Invoke-Node $homeBtn
    if (-not (Wait-Until { Find-ById (Get-Tree $Root) 'LibrarySearchBox' } 15 500)) { throw 'the library did not come back after HomeButton' }
    [void](Wait-Ready $Root -TimeoutSec 15)
}

function Get-LogCount {
    $log = Join-Path $Out 'probe-log.txt'
    if (-not (Test-Path -LiteralPath $log)) { return 0 }
    return @(Get-Content -LiteralPath $log).Count
}

function Show-ProbeError {
    $err = Join-Path $Out 'probe-error.txt'
    if (Test-Path -LiteralPath $err) { Get-Content -LiteralPath $err | Select-Object -First 15 | ForEach-Object { Write-Host "    $_" } }
}

function Request-Report {
    # Returns $true when the report arrived without an error. An append request merges into the existing report, so it
    # waits for the probe's log line instead of the file.
    param([string]$Surface, [string]$Size, [string]$CultureDir, [switch]$Append)
    $report = Join-Path $CultureDir "$Surface.$Size.json"
    $err = Join-Path $Out 'probe-error.txt'
    Remove-Item -LiteralPath $err -Force -ErrorAction SilentlyContinue
    if (-not $Append) { Remove-Item -LiteralPath $report -Force -ErrorAction SilentlyContinue }
    $logBefore = Get-LogCount
    $body = [ordered]@{ surface = $Surface; size = $Size }
    if ($Append) { $body.append = $true }
    Send-Request $body
    $what = if ($Append) { "$Surface ($Size, a scroll step)" } else { "$Surface ($Size)" }

    $deadline = [datetime]::UtcNow.AddSeconds(10)
    while ([datetime]::UtcNow -lt $deadline) {
        $done = if ($Append) { (Get-LogCount) -gt $logBefore } else { Test-Path -LiteralPath $report }
        if ($done) {
            # The probe writes a per-element error just after the report: give it a moment.
            Start-Sleep -Milliseconds 600
            if (Test-Path -LiteralPath $err) { Fail "probe error for $what (the report was written):"; Show-ProbeError; return $false }
            return $true
        }
        if (Test-Path -LiteralPath $err) {
            Start-Sleep -Milliseconds 300
            Fail "probe error for ${what}:"; Show-ProbeError; return $false
        }
        Start-Sleep -Milliseconds 200
    }
    Fail "no report for $what"
    Show-ProbeError
    # A request the probe never read must not answer the next one.
    Remove-Item -LiteralPath (Join-Path $Out 'request.json') -Force -ErrorAction SilentlyContinue
    return $false
}

function Get-ScrollContainers {
    # On-screen elements under $Scope that scroll vertically, at most 3.
    param($Scope)
    $hits = @()
    foreach ($e in (@($Scope) + @(Get-Tree $Scope))) {
        if ($hits.Count -ge 3) { break }
        try {
            if ($e.Current.IsOffscreen) { continue }
            $sp = $null
            if (-not $e.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern, [ref]$sp)) { continue }
            if ($sp.Current.VerticallyScrollable) { $hits += $e }
        } catch {}
    }
    return $hits
}

function Measure-Scrolled {
    # Each container a viewport at a time, top to bottom, an append request per step, then back where it was.
    param($Scope, $S, $Size, [string]$CultureDir)
    $notes = @()
    foreach ($c in (Get-ScrollContainers $Scope)) {
        $sp = $c.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
        $orig = $sp.Current.VerticalScrollPercent
        $view = [math]::Max(1.0, $sp.Current.VerticalViewSize)
        $label = "$($c.Current.ClassName)$(if ($c.Current.AutomationId) { '#' + $c.Current.AutomationId })"
        $steps = 0
        try {
            $p = 0.0
            while ($steps -lt 40 -and $p -lt 100) {
                $p = [math]::Min(100.0, $p + $view)
                $sp.SetScrollPercent(-1, $p)
                Wait-Idle 700
                $steps++
                [void](Request-Report $S.Name $Size.Text $CultureDir -Append)
            }
        }
        finally {
            try { $sp.SetScrollPercent(-1, $orig); Wait-Idle 400 } catch { Fail "$($S.Name): could not scroll $label back: $($_.Exception.Message)" }
        }
        $notes += "$label $steps steps (view $([math]::Round($view, 1))%)"
    }
    $script:RunLines.Add("$($CultureDir | Split-Path -Leaf) $($Size.Text) $($S.Name) scrolled: $(if ($notes) { $notes -join '; ' } else { 'none' })")
    Log "  scrolled: $(if ($notes) { $notes -join '; ' } else { 'none' })"
}

function Measure-Surface {
    param($Root, $S, $Size, [string]$CultureDir)
    if (Test-ModalOpen -Root $Root) { throw "a modal is open before $($S.Name): $(Get-ModalNames $Root)" }
    $opened = $false
    try {
        $scope = $Root
        if ($S.Kind -eq 'window') {
            if (-not (Find-ById (Get-Tree $Root) $S.Ready)) { throw "$($S.Ready) not found: $($S.Name) is not on screen" }
        }
        else {
            $btn = Find-ById (Get-Tree $Root) $S.Opener
            if ($null -eq $btn) { throw "$($S.Opener) not found: is the right view shown?" }
            Invoke-Node $btn
            $opened = $true
            if ($S.Kind -eq 'overlay') {
                if (-not (Wait-Until { Find-ById (Get-Tree $Root) $S.Ready } 10 400)) { throw "$($S.Name) did not open ($($S.Ready) absent)" }
                [void](Wait-Ready $Root -TimeoutSec 15)
            }
            else {
                if (-not (Wait-Until { Test-ModalOpen -Root $Root } 10 400)) { throw "$($S.Name) did not open (no modal after $($S.Opener))" }
                Wait-Idle 1500
                $scope = Get-ModalElement $Root
                Log "  opened $($S.Name): '$($scope.Current.Name)'"
                if ($scope.Current.ClassName -eq '#32770') { throw "$($S.Opener) opened a native picker" }
            }
        }
        if (Request-Report $S.Name $Size.Text $CultureDir) {
            Log "  report $($S.Name).$($Size.Text)"
            Measure-Scrolled $scope $S $Size $CultureDir
        }
    }
    finally {
        if ($opened) {
            if ($S.Kind -eq 'overlay') {
                $b = Find-ById (Get-Tree $Root) $S.CloseId
                if ($null -ne $b) { Invoke-Node $b }
                if (-not (Wait-Until { -not (Find-ById (Get-Tree $Root) $S.Ready) } 10 400)) { throw "$($S.Name) did not close" }
                [void](Wait-Ready $Root -TimeoutSec 15)
            }
            else { Close-Modal $Root }
        }
        Assert-NoModal -Root $Root
    }
}

function Set-WindowSize {
    param($Root, $Size, [double]$Scale)
    $wp = $null
    if ($Root.TryGetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern, [ref]$wp) -and
        $wp.Current.WindowVisualState -ne [System.Windows.Automation.WindowVisualState]::Normal) {
        $wp.SetWindowVisualState([System.Windows.Automation.WindowVisualState]::Normal)
        Wait-Idle 800
    }
    $tp = $Root.GetCurrentPattern([System.Windows.Automation.TransformPattern]::Pattern)
    if (-not $tp.Current.CanResize) { throw 'the window cannot be resized' }
    $tp.Resize([math]::Round($Size.W * $Scale), [math]::Round($Size.H * $Scale))
    Wait-Idle 1200
    [void](Wait-Ready $Root -TimeoutSec 15)
    $r = $Root.Current.BoundingRectangle
    return ('{0}x{1} px' -f [int]$r.Width, [int]$r.Height)
}

# ---------- the run ----------

$script:RunLines.Add("started $([datetime]::UtcNow.ToString('O', [System.Globalization.CultureInfo]::InvariantCulture))")
$script:RunLines.Add("exe $Exe")
$script:RunLines.Add("probe $(if ($NoProbe) { 'off (-NoProbe)' } else { 'on' })")
$script:RunLines.Add("cultures $($Cultures -join ',')")
$script:RunLines.Add("sizes $($Sizes -join ',') (DIPs)")
$script:RunLines.Add("measured $(($measurable | ForEach-Object { "$($_.Name)[$($_.Needs)]" }) -join ', ')")
$script:RunLines.Add("activeGameId at start '$startActive'")

foreach ($c in $Cultures) {
    $cname = $cultureNames[$c]
    Log "== $c =="
    $cultureDir = Join-Path $Out $cname
    Remove-Item -LiteralPath $cultureDir -Recurse -Force -ErrorAction SilentlyContinue
    foreach ($f in @('request.json', 'request.tmp', 'probe-error.txt')) {
        Remove-Item -LiteralPath (Join-Path $Out $f) -Force -ErrorAction SilentlyContinue
    }

    $psi = New-Object System.Diagnostics.ProcessStartInfo $Exe
    $psi.UseShellExecute = $false
    $psi.WorkingDirectory = Split-Path -Parent $Exe
    $psi.Environment['MMB_UI_LANGUAGE'] = $c
    if ($NoProbe) { [void]$psi.Environment.Remove('MMB_LAYOUT_PROBE') } else { $psi.Environment['MMB_LAYOUT_PROBE'] = $Out }
    $proc = [System.Diagnostics.Process]::Start($psi)
    $root = $null; $gid = $null; $libraryShown = $false
    try {
        $hwnd = Wait-Until { $proc.Refresh(); if ($proc.HasExited) { throw "the App exited at start (code $($proc.ExitCode))" }
                             if ($proc.MainWindowHandle -ne 0) { $proc.MainWindowHandle } } 60 500
        if (-not $hwnd) { throw 'the App showed no window in 60 seconds' }
        $hwnd = [IntPtr]$hwnd
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
        if (-not (Wait-Until { Find-ById (Get-Tree $root) 'SettingsButton' } 40 500)) { throw 'SettingsButton never appeared' }
        [void](Wait-Ready $root)

        if ($cname -ne 'en-US') {
            $shown = Get-Text (Find-ById (Get-Tree $root) 'SettingsButton')
            if ($shown -eq $enSettingsName) { throw "culture $c did not take" }
            Log "  culture took: SettingsButton reads '$shown'"
        }
        if (Test-ModalOpen -Root $root) { throw "a modal is open at start: $(Get-ModalNames $root)" }
        if (-not (Find-ById (Get-Tree $root) 'LibrarySearchBox')) { throw 'the App did not start on the library' }
        $libraryShown = $true

        $scale = [LayoutDpi]::GetDpiForWindow($hwnd) / 96.0
        $script:RunLines.Add("$c scale $scale (GetDpiForWindow/96)")
        Log "  scale $scale"

        if (@($measurable | Where-Object Needs -eq 'game-view').Count -gt 0) {
            if ($GameId) { $gid = $GameId; $by = '-GameId' }
            elseif ($startActive -and (Find-ById (Get-Tree $root) ('GameRow.' + $startActive))) { $gid = $startActive; $by = 'the active game' }
            else {
                $gid = Get-FirstGameId $root
                if (-not $gid) { throw 'the library lists no game, so no game-view surface can be measured' }
                $by = $script:GamePickedBy
                Write-Host "WARNING: no active game to keep; opening $gid makes it the active game."
                $script:RunLines.Add("WARNING: there was no active game; the run leaves $gid as the active game")
            }
            $script:RunLines.Add("$c game $gid (picked by $by)")
        }

        foreach ($size in $parsedSizes) {
            $got = Set-WindowSize $root $size $scale
            Log "-- $($size.Text) DIPs -> window $got"
            $script:RunLines.Add("$c $($size.Text) window $got")
            foreach ($needs in @('library', 'game-view')) {
                $group = @($measurable | Where-Object Needs -eq $needs)
                if ($group.Count -eq 0) { continue }
                if ($needs -eq 'game-view') {
                    try { Enter-GameView $root $gid }
                    catch {
                        Fail "game view ($c $($size.Text)): $($_.Exception.Message)"
                        Close-Modal $root
                        foreach ($s in $group) { Fail "not measured: $($s.Name) ($c $($size.Text)), the game view did not open" }
                        Exit-GameView $root
                        continue
                    }
                }
                foreach ($s in $group) {
                    try { Measure-Surface $root $s $size $cultureDir }
                    catch {
                        Fail "$($s.Name) ($c $($size.Text)): $($_.Exception.Message)"
                        Close-Modal $root   # throws when a modal cannot be closed: the culture stops
                    }
                    if ($script:PickerSeen) { throw 'a native picker opened; the run stops' }
                }
                if ($needs -eq 'game-view') { Exit-GameView $root }
            }
        }
    }
    catch {
        Fail "$c stopped: $($_.Exception.Message)"
    }
    finally {
        if ($null -ne $root -and -not $proc.HasExited) {
            try { Close-Modal $root } catch { Fail "$c could not close a modal: $($_.Exception.Message)" }
            # Put the active game back when this run opened another one.
            if ($libraryShown -and $gid -and $startActive -and $gid -ne $startActive) {
                try {
                    Exit-GameView $root
                    Enter-GameView $root $startActive
                    Exit-GameView $root
                    Log "  reopened $startActive to keep the active game"
                } catch { Fail "$c could not reopen the active game ${startActive}: $($_.Exception.Message)" }
            }
            try { $root.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() }
            catch { Fail "$c WindowPattern.Close failed: $($_.Exception.Message)" }
        }
        if (-not $proc.WaitForExit(30000)) {
            Fail "the App (pid $($proc.Id)) did not exit within 30 seconds of WindowPattern.Close(); it is still running. Close it by hand."
        }
        else { Log "  App closed (exit $($proc.ExitCode))" }
        Remove-Item -LiteralPath (Join-Path $Out 'request.json'), (Join-Path $Out 'request.tmp') -Force -ErrorAction SilentlyContinue
    }
    if (@(Get-Process ModManager.App -ErrorAction SilentlyContinue).Count -gt 0) {
        Fail 'a ModManager.App is still running; stopping before the next culture'
        break
    }
}

$endActive = Read-ActiveGame
Write-Host "activeGameId at start: '$startActive', at end: '$endActive'"
$script:RunLines.Add("activeGameId at end '$endActive'")
if ($startActive -and $endActive -ne $startActive) { Fail "the active game moved from '$startActive' to '$endActive'" }

[System.IO.File]::WriteAllText((Join-Path $Out 'run.txt'), (($script:RunLines -join "`n") + "`n"),
    (New-Object System.Text.UTF8Encoding($false)))

# ---------- compare with the baseline ----------

Log '== layout-check =='
$check = & dotnet run --project (Join-Path $repo 'tools/L10n/L10n.csproj') -c Release --artifacts-path (Join-Path $repo 'bin/art-tool') `
    -- layout-check --in $Out 2>&1
$checkExit = $LASTEXITCODE
$check | ForEach-Object { Write-Host "  $_" }
switch ($checkExit) {
    0 { Log '  no new findings' }
    1 { Fail "layout-check found $(@($check | Where-Object { "$_" -match "`t" }).Count) new finding(s)" }
    default { Fail "layout-check could not compare (exit $checkExit)" }
}

Log "unmeasured: $($unmeasured.Count) surfaces, listed in $(Join-Path $Out 'unmeasured.txt')"
if ($script:Failures.Count -gt 0) {
    Log "FAILED: $($script:Failures.Count) failure(s)"
    $script:Failures | ForEach-Object { Write-Host "  $_" }
    exit 1
}
Log 'OK'
exit 0
