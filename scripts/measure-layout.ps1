<#
.SYNOPSIS
    L7's layout harness: measure every surface the app can open read-only, in each culture and window size.

.DESCRIPTION
    Spec: docs/superpowers/specs/2026-12-15-l7-layout-in-every-language-design.md ("The harness").

    For each culture the harness starts the Debug App with MMB_UI_LANGUAGE (the culture) and MMB_LAYOUT_PROBE (the -Out
    folder) set on that process only. It checks the culture took, then for each size resizes the window and, per
    measurable surface: opens it by AutomationId, writes <Out>/request.json, waits up to 10 seconds for the probe's
    report at <Out>/<culture>/<surface>.<size>.json, and closes the surface. The app is closed with
    WindowPattern.Close() in a finally. Then `L10n layout-check --in <Out>` compares every report with the baseline.

    Measurable surfaces come from scripts/walk-surfaces.psd1: kinds settings, dialog, overlay and window, plus entries
    with LayoutOpen. Every other surface goes to <Out>/unmeasured.txt with its reason, so absence is said out loud.

    Language-free on purpose: nothing is matched by a title or a button name. Surfaces open by AutomationId, a dialog is
    detected with Test-ModalOpen and closed with Escape, and dialog titles appear only in the log. Nothing inside a
    surface is pressed. Opening a game (GameRow.<id>) sets it as the active game, as the text walk does.

    Exit 0: clean. Exit 1: a failure or a new finding. Exit 2: refused to start (626 already running, bad arguments).

.PARAMETER Cultures
    Culture tags. Default en-US, de-DE, ru-RU, zh-Hans.

.PARAMETER Sizes
    Window sizes in DIPs, WIDTHxHEIGHT. Default 1280x800 and 1024x700.

.PARAMETER GameId
    The game whose mod view the game-view surfaces are measured in. Default: the first game in the library list.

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
Add-Type -AssemblyName System.Windows.Forms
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

# ---------- helpers ----------

$script:Failures = New-Object System.Collections.Generic.List[string]
$script:RunLines = New-Object System.Collections.Generic.List[string]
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
    # The element Test-ModalOpen names, so Escape can be aimed at it. Same rule: an on-screen Window or Dialog that is not
    # the app's own window.
    # A ContentDialog surfaces as two windows (the smoke layer, then the dialog), so the LAST one is the dialog.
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

function Close-Modal {
    # Escape on the modal, never a button: a ContentDialog's Escape returns None and runs no button handler, and a
    # native picker's Escape is Cancel.
    param($Root, [IntPtr]$Hwnd)
    for ($try = 0; $try -lt 3; $try++) {
        $title = Test-ModalOpen -Root $Root
        if (-not $title) { return }
        $el = Get-ModalElement $Root
        # A native dialog (a file picker) has its own window: Escape must go there, not to the app's window.
        $target = $Hwnd
        if ($el) { try { if ($el.Current.NativeWindowHandle -ne 0) { $target = [IntPtr]$el.Current.NativeWindowHandle } } catch {} }
        [void][Win32Windows]::BringWindowToTop($target)
        [void][Win32Windows]::SetForegroundWindow($target)
        if ($el) { try { $el.SetFocus() } catch {} }
        Start-Sleep -Milliseconds 300
        [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
        [void](Wait-Until { -not (Test-ModalOpen -Root $Root) } 5 400)
    }
    Assert-NoModal -Root $Root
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
            $ids = @($item) + @(Get-Tree $item -MaxDepth 3 -Budget 50)
            foreach ($x in $ids) {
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
    $m = Test-ModalOpen -Root $Root
    if ($m) { throw "a modal opened with the game view: $(Get-ModalNames $Root)" }
}

function Exit-GameView {
    param($Root)
    $homeBtn = Find-ById (Get-Tree $Root) 'HomeButton'
    if ($null -eq $homeBtn) { return }
    Invoke-Node $homeBtn
    if (-not (Wait-Until { Find-ById (Get-Tree $Root) 'LibrarySearchBox' } 15 500)) { throw 'the library did not come back after HomeButton' }
    [void](Wait-Ready $Root -TimeoutSec 15)
}

function Request-Report {
    # Atomic: write a temp file in the same folder, then rename. Returns $true when the report arrived without an error.
    param([string]$Surface, [string]$Size, [string]$CultureDir)
    $report = Join-Path $CultureDir "$Surface.$Size.json"
    $err = Join-Path $Out 'probe-error.txt'
    Remove-Item -LiteralPath $report, $err -Force -ErrorAction SilentlyContinue
    $tmp = Join-Path $Out 'request.tmp'
    $json = [ordered]@{ surface = $Surface; size = $Size } | ConvertTo-Json -Compress
    [System.IO.File]::WriteAllText($tmp, $json, (New-Object System.Text.UTF8Encoding($false)))
    Move-Item -LiteralPath $tmp -Destination (Join-Path $Out 'request.json') -Force

    $deadline = [datetime]::UtcNow.AddSeconds(10)
    while ([datetime]::UtcNow -lt $deadline) {
        if (Test-Path -LiteralPath $report) {
            # The probe writes a per-element error just after the report: give it a moment.
            Start-Sleep -Milliseconds 600
            if (Test-Path -LiteralPath $err) {
                Fail "probe error for $Surface $Size (the report was written):"
                Get-Content -LiteralPath $err | Select-Object -First 15 | ForEach-Object { Write-Host "    $_" }
                return $false
            }
            return $true
        }
        if (Test-Path -LiteralPath $err) {
            Start-Sleep -Milliseconds 300
            if (-not (Test-Path -LiteralPath $report)) {
                Fail "probe error for $Surface $Size (no report):"
                Get-Content -LiteralPath $err | Select-Object -First 15 | ForEach-Object { Write-Host "    $_" }
                return $false
            }
        }
        Start-Sleep -Milliseconds 200
    }
    Fail "no report for $Surface ($Size)"
    if (Test-Path -LiteralPath $err) { Get-Content -LiteralPath $err | Select-Object -First 15 | ForEach-Object { Write-Host "    $_" } }
    # A request the probe never read must not answer the next surface.
    Remove-Item -LiteralPath (Join-Path $Out 'request.json') -Force -ErrorAction SilentlyContinue
    return $false
}

function Measure-Surface {
    param($Root, [IntPtr]$Hwnd, $S, $Size, [string]$CultureDir)
    $m = Test-ModalOpen -Root $Root
    if ($m) { throw "a modal is open before $($S.Name): $(Get-ModalNames $Root)" }
    $opened = $false
    try {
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
                $title = Wait-Until { Test-ModalOpen -Root $Root } 10 400
                if (-not $title) { throw "$($S.Name) did not open (no modal after $($S.Opener))" }
                $dlgEl = Get-ModalElement $Root
                Log "  opened $($S.Name): '$(if ($dlgEl) { $dlgEl.Current.Name } else { $title })'"
                Wait-Idle 1500
            }
        }
        if (Request-Report $S.Name $Size.Text $CultureDir) { Log "  report $($S.Name).$($Size.Text)" }
    }
    finally {
        if ($opened) {
            if ($S.Kind -eq 'overlay') {
                $b = Find-ById (Get-Tree $Root) $S.CloseId
                if ($null -ne $b) { Invoke-Node $b }
                if (-not (Wait-Until { -not (Find-ById (Get-Tree $Root) $S.Ready) } 10 400)) { throw "$($S.Name) did not close" }
                [void](Wait-Ready $Root -TimeoutSec 15)
            }
            else { Close-Modal $Root $Hwnd }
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
    $root = $null; $hwnd = [IntPtr]::Zero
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
        $m = Test-ModalOpen -Root $root
        if ($m) { throw "a modal is open at start ('$m')" }
        if (-not (Find-ById (Get-Tree $root) 'LibrarySearchBox')) { throw 'the App did not start on the library' }

        $scale = [LayoutDpi]::GetDpiForWindow($hwnd) / 96.0
        $script:RunLines.Add("$c scale $scale (GetDpiForWindow/96)")
        Log "  scale $scale"

        $gid = $GameId
        if (-not $gid -and @($measurable | Where-Object Needs -eq 'game-view').Count -gt 0) {
            $gid = Get-FirstGameId $root
            if (-not $gid) { throw 'the library lists no game, so no game-view surface can be measured' }
            $script:RunLines.Add("$c game $gid (picked by $script:GamePickedBy)")
        }
        elseif ($gid) { $script:RunLines.Add("$c game $gid (-GameId)") }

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
                        Close-Modal $root $hwnd
                        foreach ($s in $group) { Fail "not measured: $($s.Name) ($c $($size.Text)), the game view did not open" }
                        Exit-GameView $root
                        continue
                    }
                }
                foreach ($s in $group) {
                    try { Measure-Surface $root $hwnd $s $size $cultureDir }
                    catch {
                        Fail "$($s.Name) ($c $($size.Text)): $($_.Exception.Message)"
                        Close-Modal $root $hwnd   # throws when a modal cannot be closed: the culture stops
                    }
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
            try { Close-Modal $root $hwnd } catch { Fail "$c could not close a modal: $($_.Exception.Message)" }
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
