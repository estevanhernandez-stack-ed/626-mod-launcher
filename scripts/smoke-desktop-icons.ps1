<#
.SYNOPSIS
    Live smoke for desktop icons and the mod626: link (spec 2026-12-29, outside activation, slices 1 and 2).

.DESCRIPTION
    Starts the Debug App through a real mod626: link, the way the shell does, against a throwaway fixture game, and
    reads the result off the disk (the vanilla stash, the mod folder), the process list and the UIA tree.

    Safety, all of it enforced here:
      - Refuses to run while ModManager.App is running, and afterwards touches only a ModManager.App whose path is the
        Debug exe it was given. It starts and stops its own ModManager.Mcp child (the fixture registers through it) and
        never touches another Mcp.
      - Only the fixture's fake exe (a sleeping stub this script compiles) is ever started by a launch. No real game.
      - Backs up games.json, app-settings.json, launch-log.json, library-check.json and HKCU\Software\Classes\mod626, and puts each
        back in a finally, byte for byte (library-check.json too: the App's daily check can write it). The key is deleted if it was absent before.
      - Closes a 626 it started through UIA WindowPattern.Close(). It stops a process id only after that has failed
        for a timeout, and says so in the report.
      - Never writes to the real Desktop: icon files go to a scratch folder under OutDir.
      - Never moves a real mod. The fixture's three .pak files are the only mods in play.

    Exit 0: every executable case passed. The report ends "N verified, M require a human".

.PARAMETER Exe
    Debug App to drive. Build it with: dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -p:Version=0.32.0
    The Debug Mcp is also needed (the fixture registers through it): dotnet build src/ModManager.Mcp/ModManager.Mcp.csproj -c Debug

.PARAMETER OutDir
    Scratch folder: the fixture, the icon files, backups and results.json. Refused when it already holds a fixture
    folder (a previous run did not finish; remove it first).

.PARAMETER Only
    Run just these case ids.
#>
[CmdletBinding()]
param(
    [string]$Exe,
    [string]$OutDir,
    [string[]]$Only
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'uia-lib.ps1')

if (-not $Exe)    { $Exe = Join-Path $repo 'src/ModManager.App/bin/x64/Debug/net10.0-windows10.0.19041.0/ModManager.App.exe' }
if (-not $OutDir) { $OutDir = Join-Path $repo 'artifacts/smoke-desktop-icons' }
$mcpExe = Join-Path $repo 'src/ModManager.Mcp/bin/Debug/net10.0/ModManager.Mcp.exe'
foreach ($need in @($Exe, $mcpExe)) { if (-not (Test-Path -LiteralPath $need)) { throw "not built: $need" } }
$Exe = (Resolve-Path -LiteralPath $Exe).Path
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$OutDir = (Resolve-Path -LiteralPath $OutDir).Path

# Only the Debug exe this script was given counts as a 626: another build of the App is never read, closed or stopped.
function Get-DebugApps { @(Get-Process ModManager.App -EA SilentlyContinue | Where-Object { try { $_.Path -eq $Exe } catch { $false } }) }
function Get-AppRoot {
    $p = Get-DebugApps | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
    if (-not $p) { return $null }
    return [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
}

# Refuse before anything is touched. Never kill an app this script did not start.
if (Get-Process ModManager.App -EA SilentlyContinue) {
    Write-Host '  ModManager.App is running. Close it first; this script never closes a 626 it did not start.' -ForegroundColor Red
    exit 2
}

if (Test-Path -LiteralPath (Join-Path $OutDir 'fixture')) {
    Write-Host "  $OutDir already holds a fixture folder from an earlier run. Check games.json for 'icon-smoke-fixture', then remove the folder." -ForegroundColor Red
    exit 2
}

# English text the App shows, read from its own table so a copy edit does not break the script.
$reswPath = Join-Path $repo 'src/ModManager.App/Strings/en-US/Resources.resw'
[xml]$script:Resw = Get-Content -LiteralPath $reswPath -Raw -Encoding UTF8
function Get-AppString([string]$Key) {
    $d = $script:Resw.root.data | Where-Object { $_.name -eq $Key } | Select-Object -First 1
    if (-not $d) { throw "no string '$Key' in Resources.resw" }
    return [string]$d.value
}
$env:MMB_UI_LANGUAGE = 'en-US'   # Debug builds honour it; the sentences below are English

# ---------------------------------------------------------------- state the run owns and must give back
$dataRoot     = Join-Path $env:APPDATA 'ModManagerBuilder'
$localRoot    = Join-Path $env:LOCALAPPDATA 'ModManagerBuilder'
$gamesJson    = Join-Path $dataRoot 'games.json'
$settingsJson = Join-Path $dataRoot 'app-settings.json'
$launchLog    = Join-Path $localRoot 'launch-log.json'
$libraryCheck = Join-Path $dataRoot 'library-check.json'
$errorLog     = Join-Path $localRoot 'app-errors.log'
$regKeyPath   = 'Software\Classes\mod626'
$regExport    = Join-Path $OutDir 'mod626.reg.before'

function Get-Sha([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { return '(absent)' }
    return [System.BitConverter]::ToString([System.Security.Cryptography.SHA256]::HashData([System.IO.File]::ReadAllBytes($Path))).Replace('-', '')
}

$script:Backups = @{}
foreach ($f in @($gamesJson, $settingsJson, $launchLog, $libraryCheck)) {
    $script:Backups[$f] = @{
        Existed = (Test-Path -LiteralPath $f)
        Bytes   = $(if (Test-Path -LiteralPath $f) { [System.IO.File]::ReadAllBytes($f) } else { $null })
        Sha     = (Get-Sha $f)
    }
}
# On disk too, so a refused restore still leaves a copy to put back by hand.
foreach ($f in $script:Backups.Keys) {
    if ($script:Backups[$f].Existed) { [System.IO.File]::WriteAllBytes((Join-Path $OutDir ((Split-Path $f -Leaf) + '.run-start')), $script:Backups[$f].Bytes) }
}
$script:RegExisted = $false
$script:RegShaBefore = '(absent)'
& reg.exe query "HKCU\$regKeyPath" *> $null
if ($LASTEXITCODE -eq 0) {
    $script:RegExisted = $true
    & reg.exe export "HKCU\$regKeyPath" $regExport /y *> $null
    $script:RegShaBefore = Get-Sha $regExport
}

# ---------------------------------------------------------------- results
$script:Results = New-Object System.Collections.Generic.List[object]
$script:ForceStopped = New-Object System.Collections.Generic.List[string]
$script:MyAppPids = New-Object System.Collections.Generic.HashSet[int]
$script:FixturePids = New-Object System.Collections.Generic.HashSet[int]

function Case {
    param([string]$Id, [string]$Section, [scriptblock]$Body)
    if ($Only -and $Only -notcontains $Id) { return }
    $status = 'PASS'; $detail = ''
    $logMark = Get-LogLength
    try {
        $detail = & $Body
        if ($detail -is [array]) { $detail = ($detail -join '; ') }
    } catch {
        $status = 'FAIL'; $detail = $_.Exception.Message
    }
    try { Reset-AfterCase } catch { if ($status -eq 'PASS') { $status = 'FAIL'; $detail = "cleanup failed: $($_.Exception.Message)" } }
    $script:Results.Add([pscustomobject]@{ Case = $Id; Section = $Section; Status = $status; Detail = "$detail"; Log = (Get-LogSince $logMark) })
    $colour = if ($status -eq 'PASS') { 'Green' } else { 'Red' }
    Write-Host ("  [{0}] {1,-34} {2}" -f $status, $Id, $detail) -ForegroundColor $colour
}

function HumanOnly {
    param([string]$Id, [string]$Section, [string]$Why)
    $script:Results.Add([pscustomobject]@{ Case = $Id; Section = $Section; Status = 'NEEDS-HUMAN'; Detail = $Why; Log = '' })
    Write-Host ("  [NEEDS-HUMAN] {0,-30} {1}" -f $Id, $Why) -ForegroundColor DarkYellow
}

function Assert-True { param([bool]$Cond, [string]$Msg) if (-not $Cond) { throw $Msg } }

# ---------------------------------------------------------------- the error log
function Get-LogLength { if (Test-Path -LiteralPath $errorLog) { return (Get-Item -LiteralPath $errorLog).Length } else { return 0 } }
function Get-LogSince([long]$Offset) {
    if (-not (Test-Path -LiteralPath $errorLog)) { return '' }
    $len = (Get-Item -LiteralPath $errorLog).Length
    if ($len -le $Offset) { return '' }
    $fs = [System.IO.File]::Open($errorLog, 'Open', 'Read', 'ReadWrite')
    try { $null = $fs.Seek($Offset, 'Begin'); $buf = New-Object byte[] ($len - $Offset); $n = $fs.Read($buf, 0, $buf.Length); return [System.Text.Encoding]::UTF8.GetString($buf, 0, $n).Trim() }
    finally { $fs.Dispose() }
}
function Assert-LogClean([long]$Offset, [string[]]$AllowLike = @()) {
    $new = Get-LogSince $Offset
    foreach ($line in ($new -split "`n")) {
        $l = $line.Trim()
        if (-not $l) { continue }
        if ($l -notmatch '^\d{4}-\d\d-\d\dT[^\t]*\t[^\t]+\t') { continue }   # a stack-trace continuation belongs to the line above
        $parts = $l -split "`t", 3
        $text = $parts[2]
        if ($AllowLike | Where-Object { $text -like $_ }) { continue }
        if ($text -like 'hidden start done after*') { continue }
        if (@('activation','ui','launch','launch-check','tray','heldtext') -notcontains $parts[1]) { continue }   # other sources (update checks, feeds) are not this run's
        throw "app-errors.log gained a line: $($parts[1]) $text"
    }
}

# ---------------------------------------------------------------- JSON edits of the files the run owns
$script:JsonOpts = [System.Text.Json.JsonSerializerOptions]::new()
$script:JsonOpts.WriteIndented = $true
function Edit-Json([string]$Path, [scriptblock]$Edit) {
    $doc = [System.Text.Json.Nodes.JsonNode]::Parse([System.IO.File]::ReadAllText($Path))
    & $Edit $doc
    [System.IO.File]::WriteAllText($Path, $doc.ToJsonString($script:JsonOpts), (New-Object System.Text.UTF8Encoding($false)))
}
function Set-CloseToTray([bool]$On) {
    Edit-Json $settingsJson { param($d) $d['closeToTray'] = [System.Text.Json.Nodes.JsonValue]::Create($On) }
}

# ---------------------------------------------------------------- the agent tool (register the fixture)
function Invoke-McpTool([string]$Tool, [hashtable]$Arguments) {
    $psi = New-Object System.Diagnostics.ProcessStartInfo $mcpExe
    $psi.RedirectStandardInput = $true; $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true
    $psi.UseShellExecute = $false
    $p = [System.Diagnostics.Process]::Start($psi)
    $p.BeginErrorReadLine()
    try {
        $send = { param($o) $p.StandardInput.WriteLine(($o | ConvertTo-Json -Depth 10 -Compress)); $p.StandardInput.Flush() }
        $read = { param($id) while ($true) { $l = $p.StandardOutput.ReadLine(); if ($null -eq $l) { throw "MCP server closed" }
                  try { $m = $l | ConvertFrom-Json } catch { continue }; if ($m.id -eq $id) { return $m } } }
        & $send @{ jsonrpc = '2.0'; id = 1; method = 'initialize'; params = @{ protocolVersion = '2025-06-18'; capabilities = @{}; clientInfo = @{ name = 'smoke-desktop-icons'; version = '1' } } }
        $null = & $read 1
        & $send @{ jsonrpc = '2.0'; method = 'notifications/initialized' }
        & $send @{ jsonrpc = '2.0'; id = 2; method = 'tools/call'; params = @{ name = $Tool; arguments = $Arguments } }
        return ((& $read 2).result.content | Select-Object -First 1).text | ConvertFrom-Json
    }
    finally { try { $p.StandardInput.Close() } catch {}; if (-not $p.WaitForExit(5000)) { $p.Kill() } }   # this script's own MCP child
}

# ---------------------------------------------------------------- the fixture
$fx          = Join-Path $OutDir 'fixture'
$fxGame      = Join-Path $fx 'FixtureGame'
$fxExe       = Join-Path $fxGame 'FixtureGame.exe'
$fxMods      = Join-Path $fxGame 'FixtureGame\Content\Paks\~mods'
$fxName      = 'Icon Smoke Fixture'
$fxPaks      = @('IconFixture1_P.pak', 'IconFixture2_P.pak', 'IconFixture3_P.pak')
$script:FxId = $null

function New-FixtureExe {
    # A stub that sleeps 60 s, with no console window. Compiled with the .NET Framework csc that ships with Windows.
    $csc = @('C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe', 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe') | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $csc) { throw 'no csc.exe to build the fixture exe' }
    New-Item -ItemType Directory -Force -Path $fxGame | Out-Null
    $src = Join-Path $OutDir 'FixtureGame.cs'
    Set-Content -LiteralPath $src -Value 'class P { static void Main() { System.Threading.Thread.Sleep(60000); } }' -Encoding ascii
    & $csc /nologo /target:winexe "/out:$fxExe" $src | Out-Null
    if (-not (Test-Path -LiteralPath $fxExe)) { throw 'fixture exe was not built' }
}

function Get-FixtureProcs {
    @(Get-Process FixtureGame -EA SilentlyContinue | Where-Object { try { $_.Path -eq $fxExe } catch { $false } })
}

function Stop-FixtureProcs {
    # Only the fixture's own stub, matched by its exact path.
    foreach ($p in (Get-FixtureProcs)) { [void]$script:FixturePids.Add($p.Id); try { Stop-Process -Id $p.Id -Force } catch {} }
    $deadline = [datetime]::UtcNow.AddSeconds(10)
    while ((Get-FixtureProcs).Count -gt 0 -and [datetime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 200 }
}

function Reset-FixtureFiles {
    Stop-FixtureProcs
    foreach ($d in @((Join-Path $fxGame 'FixtureGame'), (Join-Path $fx '_626mods'))) {
        if (Test-Path -LiteralPath $d) {
            Assert-True ($d.StartsWith($fx, [System.StringComparison]::OrdinalIgnoreCase)) "refusing to delete outside the fixture: $d"
            Remove-Item -LiteralPath $d -Recurse -Force
        }
    }
    New-Item -ItemType Directory -Force -Path $fxMods | Out-Null
    foreach ($n in $fxPaks) { Set-Content -LiteralPath (Join-Path $fxMods $n) -Value "SMOKE626 inert $n" -Encoding ascii }
}

function Register-Fixture {
    New-FixtureExe
    Reset-FixtureFiles
    $r = Invoke-McpTool 'register_game' @{ name = $fxName; gameRoot = $fxGame; engine = 'ue-pak' }
    Assert-True ($r.ok -and -not $r.alreadyRegistered) "fixture registration failed: $($r | ConvertTo-Json -Compress)"
    $script:FxId = $r.gameId
    # A launch target: register_game finds none for a custom folder. Edited while no 626 runs.
    $target = '{"label":"Play (fixture)","kind":"exe","target":' + (ConvertTo-Json $fxExe) + ',"args":null,"workingDir":' + (ConvertTo-Json $fxGame) + ',"isDefault":true}'
    Edit-Json $gamesJson {
        param($d)
        $g = $d['games'].AsArray() | Where-Object { $_['id'].ToString() -eq $script:FxId } | Select-Object -First 1
        $g['launchTargets'] = [System.Text.Json.Nodes.JsonNode]::Parse("[$target]")
    }
}

function Set-FixtureManifestId([string]$ManifestId) {
    Edit-Json $gamesJson {
        param($d)
        $g = $d['games'].AsArray() | Where-Object { $_['id'].ToString() -eq $script:FxId } | Select-Object -First 1
        if ($ManifestId) { $g['manifestId'] = [System.Text.Json.Nodes.JsonValue]::Create($ManifestId) }
        else { [void]$g.AsObject().Remove('manifestId') }
    }
}

function Get-FixtureState {
    $live = @(Get-ChildItem -LiteralPath $fxMods -File -EA SilentlyContinue | ForEach-Object Name | Sort-Object)
    $held = @(Get-ChildItem -LiteralPath $fx -Recurse -File -Filter *.pak -EA SilentlyContinue |
        Where-Object { $_.DirectoryName -ne $fxMods } | ForEach-Object Name | Sort-Object)
    $stashFile = Get-ChildItem -LiteralPath $fx -Recurse -File -Filter vanilla-stash.json -EA SilentlyContinue | Select-Object -First 1
    $stashNames = @()
    if ($stashFile) { $stashNames = @((Get-Content -LiteralPath $stashFile.FullName -Raw | ConvertFrom-Json).modRows | ForEach-Object name | Sort-Object) }
    [pscustomobject]@{
        Live = $live; Held = $held; HasStash = ($null -ne $stashFile); StashNames = $stashNames
        Running = (Get-FixtureProcs).Count
        Text = "live=[$($live -join ',')] held=[$($held -join ',')] stash=$([bool]$stashFile)[$($stashNames -join ',')]"
    }
}

function Assert-Modded($S, [string]$Why) {
    Assert-True ((-not $S.HasStash) -and ($S.Live.Count -eq 3) -and ($S.Held.Count -eq 0)) "$Why : expected 3 mods live, no stash, none held; got $($S.Text)"
}
function Assert-Vanilla($S, [string]$Why) {
    Assert-True ($S.HasStash -and ($S.Live.Count -eq 0) -and ($S.Held.Count -eq 3) -and ($S.StashNames.Count -eq 3)) "$Why : expected a stash naming 3 mods, 3 held, none live; got $($S.Text)"
    # The stash names every mod moved: each held pak has a stash row, so nothing is stranded.
    foreach ($h in @($S.Held | ForEach-Object { $_ -replace '\.pak$', '' })) {
        Assert-True (@($S.StashNames | Where-Object { $h -like "$_*" }).Count -ge 1) "$Why : held mod $h is not named in the stash ($($S.StashNames -join ','))"
    }
}

# ---------------------------------------------------------------- the link, the apps, the windows
function Get-Apps { $a = @(Get-DebugApps); foreach ($p in $a) { [void]$script:MyAppPids.Add($p.Id) }; return $a }

function Test-HasWindow($Proc) { try { $Proc.Refresh(); return ($Proc.MainWindowHandle -ne 0) } catch { return $false } }

function Close-App($Proc, [int]$TimeoutSec = 20) {
    # The supported way: ask the window to close. A hidden 626 has no window to ask.
    try {
        $Proc.Refresh()
        if ($Proc.MainWindowHandle -ne 0) {
            $root = $script:A::FromHandle($Proc.MainWindowHandle)
            $root.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
        }
    } catch {}
    if ($Proc.WaitForExit($TimeoutSec * 1000)) { return $true }
    return $false
}

function Stop-AppByPid($Proc, [string]$Why) {
    # Last resort, by the id this script saw start, after the supported path failed for its timeout. Reported.
    $script:ForceStopped.Add("pid $($Proc.Id): $Why")
    try { Stop-Process -Id $Proc.Id -Force } catch {}
}

function Reset-AfterCase {
    # A case that leaves a 626 or the fixture stub running puts them away before the next one, pass or fail.
    foreach ($p in (Get-Apps)) {
        if (-not (Close-App $p 20)) {
            if (-not $p.WaitForExit(40000)) { Stop-AppByPid $p 'did not exit after WindowPattern.Close() and 60 s' }
        }
    }
    Stop-FixtureProcs
}

# Start the link the way the shell does, then follow the 626 it starts. Returns what the run looked like.
function Invoke-Link([string]$Target, [int]$ExitWithinSec = 60, [int]$SeeSec = 25) {
    $before = @((Get-Apps) | ForEach-Object Id)
    Start-Process -FilePath $Target
    $res = [pscustomobject]@{ Pid = $null; WindowSeen = $false; Exited = $false; Seconds = 0.0; Pids = @() }
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $proc = $null
    while ($clock.Elapsed.TotalSeconds -lt $SeeSec -and -not $proc) {
        $proc = (Get-Apps) | Where-Object { $before -notcontains $_.Id } | Select-Object -First 1
        if (-not $proc) { Start-Sleep -Milliseconds 100 }
    }
    Assert-True ($null -ne $proc) "no 626 started within $SeeSec s of $Target"
    $res.Pid = $proc.Id
    while ($clock.Elapsed.TotalSeconds -lt $ExitWithinSec) {
        foreach ($a in (Get-Apps)) { if (Test-HasWindow $a) { $res.WindowSeen = $true } }
        if ($proc.HasExited) { $res.Exited = $true; break }
        if ($res.WindowSeen) { break }
        Start-Sleep -Milliseconds 250
    }
    $res.Seconds = [math]::Round($clock.Elapsed.TotalSeconds, 1)
    $res.Pids = @((Get-Apps) | ForEach-Object Id)
    return $res
}

function Wait-Until([scriptblock]$Cond, [int]$Sec, [string]$What) {
    $deadline = [datetime]::UtcNow.AddSeconds($Sec)
    while ([datetime]::UtcNow -lt $deadline) { if (& $Cond) { return } Start-Sleep -Milliseconds 300 }
    throw "timed out after $Sec s waiting for $What"
}

function Get-RunningApp { (Get-Apps | Select-Object -First 1) }

function Wait-Notice([int]$Sec = 40) {
    $found = $null
    Wait-Until {
        $root = Get-AppRoot
        if ($root) { $n = Find-ById (Get-Tree $root) 'ActivationNotice'; if ($n) { $script:found = $n; return $true } }
        return $false
    } $Sec 'the ActivationNotice'
    return $script:found
}

function Assert-Exited($Proc, [int]$Sec, [string]$Why) {
    Assert-True ($Proc.WaitForExit($Sec * 1000)) "$Why : 626 (pid $($Proc.Id)) was still running after $Sec s"
}

function Start-Warm626([bool]$Tray) {
    # A warm Debug 626 loads the active game at start: make that the fixture, never a real game. games.json is restored at the end.
    Edit-Json $gamesJson { param($d) $d['activeGameId'] = [System.Text.Json.Nodes.JsonValue]::Create($script:FxId) }
    Set-CloseToTray $Tray
    $p = Start-Process -FilePath $Exe -PassThru
    [void]$script:MyAppPids.Add($p.Id)
    Wait-Until { Test-HasWindow $p } 30 'the 626 window'
    $root = Get-AppRoot
    Assert-True ($null -ne $root) 'no window root'
    $null = Wait-Ready $root
    return $p
}

# ---------------------------------------------------------------- icon files (DesktopIcon.FileText + Write, same bytes)
$iconDir = Join-Path $OutDir 'desktop'
function Write-IconFile([string]$Name, [string]$GameId, [string]$Mode, [string]$IconExe) {
    New-Item -ItemType Directory -Force -Path $iconDir | Out-Null
    $text = "[InternetShortcut]`r`nURL=mod626://play/$GameId`?mode=$Mode`r`nIconFile=$IconExe`r`nIconIndex=0`r`n"
    $path = Join-Path $iconDir $Name
    [System.IO.File]::WriteAllText($path, $text, [System.Text.Encoding]::Unicode)   # UTF-16 with a BOM, as DesktopIcon.Write does
    return $path
}

# ================================================================ start
Write-Host ''
Write-Host '  626 desktop icons smoke' -ForegroundColor Cyan
Write-Host "  exe: $Exe" -ForegroundColor DarkGray
Write-Host "  out: $OutDir" -ForegroundColor DarkGray
Write-Host ''

$runOk = $false
try {
    # mod626: -> the Debug exe, written as ProtocolRegistrar writes it (a dev build never registers itself).
    $k = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($regKeyPath)
    $k.SetValue('', 'URL:mod626'); $k.SetValue('URL Protocol', '')
    $k.CreateSubKey('DefaultIcon').SetValue('', '"' + $Exe + '",0')
    $k.CreateSubKey('shell\open\command').SetValue('', '"' + $Exe + '" "%1"')
    $k.Dispose()

    Set-CloseToTray $false   # inside the backed-up window, so a cold window never hides to the tray
    Register-Fixture
    Write-Host "  fixture '$script:FxId' registered; games.json and app-settings.json restored at the end" -ForegroundColor DarkGray
    Write-Host ''
    Write-Host '  -- cold starts (no 626 running) --' -ForegroundColor White

    $vanillaUrl = "mod626://play/$($script:FxId)?mode=vanilla"
    $moddedUrl  = "mod626://play/$($script:FxId)?mode=modded"

    function Assert-ColdDone($Res, [string]$Why) {
        Assert-True (-not $Res.WindowSeen) "$Why : a window appeared (the hidden path should show none)"
        Assert-True $Res.Exited "$Why : 626 had not exited after $($Res.Seconds) s"
    }
    function Assert-OneFixtureStart([string]$Why) {
        # The stub sleeps 60 s, so it is still up. Wait a moment for a second one that should not exist.
        Start-Sleep -Seconds 2
        $n = (Get-FixtureProcs).Count
        Assert-True ($n -eq 1) "$Why : expected exactly one fixture exe running, found $n"
    }

    Case 'cold-modded-to-vanilla' 'Cold start' {
        Reset-FixtureFiles
        $mark = Get-LogLength
        $r = Invoke-Link $vanillaUrl
        Assert-ColdDone $r 'modded to vanilla'
        $s = Get-FixtureState
        Assert-Vanilla $s 'modded to vanilla'
        Assert-OneFixtureStart 'modded to vanilla'
        Assert-LogClean $mark
        "no window, exited in $($r.Seconds) s, stash names $($s.StashNames.Count) mods, one fixture exe"
    }

    Case 'cold-vanilla-to-modded' 'Cold start' {
        Reset-FixtureFiles
        $null = Invoke-Link $vanillaUrl                 # set-up: the app itself steps the mods aside
        Stop-FixtureProcs
        Assert-Vanilla (Get-FixtureState) 'set-up step-aside'
        $mark = Get-LogLength
        $r = Invoke-Link $moddedUrl
        Assert-ColdDone $r 'vanilla to modded'
        $s = Get-FixtureState
        Assert-Modded $s 'vanilla to modded'
        Assert-OneFixtureStart 'vanilla to modded'
        Assert-LogClean $mark
        "no window, exited in $($r.Seconds) s, stash gone, $($s.Live.Count) mods back, one fixture exe"
    }

    Case 'cold-game-already-running' 'Cold start' {
        Reset-FixtureFiles
        $stub = Start-Process -FilePath $fxExe -PassThru
        [void]$script:FixturePids.Add($stub.Id)
        Start-Sleep -Milliseconds 800
        $before = Get-FixtureState
        $r = Invoke-Link $vanillaUrl
        Assert-True $r.WindowSeen "no window for a request on a running game (waited $($r.Seconds) s)"
        $n = Wait-Notice
        $text = Get-Text $n
        Assert-True ($null -ne (Test-ModalOpen (Get-AppRoot))) 'the notice is not a modal on screen'
        $want = (Get-AppString 'MainVm_GameRunningNothingMoved') -f $fxName
        Assert-True ($text -eq $want) "notice reads '$text', expected '$want'"
        Assert-True ($text -like "*$fxName*") 'the notice does not name the game'
        $after = Get-FixtureState
        Assert-True ($after.Text -eq $before.Text) "files moved: before $($before.Text), after $($after.Text)"
        Assert-True ($after.Running -eq 1) "expected only the stub this script started, found $($after.Running) fixture exes"
        Assert-Modded $after 'running game'
        "window opened, ActivationNotice '$text', nothing moved"
    }

    Case 'cold-unknown-game' 'Cold start' {
        Reset-FixtureFiles
        $before = Get-FixtureState
        $r = Invoke-Link 'mod626://play/no-such-game-for-smoke?mode=modded'
        Assert-True $r.WindowSeen "no window for an unknown game (waited $($r.Seconds) s)"
        $text = Get-Text (Wait-Notice)
        Assert-True ($null -ne (Test-ModalOpen (Get-AppRoot))) 'the notice is not a modal on screen'
        $want = Get-AppString 'Activation_UnknownGame'
        Assert-True ($text -eq $want) "notice reads '$text', expected '$want'"
        $after = Get-FixtureState
        Assert-True ($after.Text -eq $before.Text) "files moved: before $($before.Text), after $($after.Text)"
        Assert-True ($after.Running -eq 0) 'a fixture exe started'
        "window opened, ActivationNotice is Activation_UnknownGame, nothing moved"
    }

    Case 'cold-hostile-link' 'Cold start' {
        Reset-FixtureFiles
        $before = Get-FixtureState
        $mark = Get-LogLength
        $r = Invoke-Link 'mod626://play/..%2F..?mode=modded'
        Assert-True $r.WindowSeen "no window for a hostile link (waited $($r.Seconds) s)"
        $text = Get-Text (Wait-Notice)
        Assert-True ($null -ne (Test-ModalOpen (Get-AppRoot))) 'the notice is not a modal on screen'
        $want = Get-AppString 'Activation_UnreadableLink'
        Assert-True ($text -eq $want) "notice reads '$text', expected '$want'"
        $after = Get-FixtureState
        Assert-True ($after.Text -eq $before.Text) "files moved: before $($before.Text), after $($after.Text)"
        Assert-True ((Get-LogSince $mark) -like '*unreadable activation*') 'the log has no "unreadable activation" line'
        "window opened, ActivationNotice is Activation_UnreadableLink, nothing moved, logged"
    }

    Case 'cold-double-click' 'Cold start' {
        # Two links 200 ms apart, the second arriving while the first 626 is still on its first load. The requests run one
        # at a time: the first steps the mods aside and starts the game, and the second decides after that, so it finds the
        # game running and says so. Never a second step-aside, and never the busy refusal (found by this case 2026-12-29).
        Reset-FixtureFiles
        $mark = Get-LogLength
        Start-Process -FilePath $vanillaUrl
        Start-Sleep -Milliseconds 200
        Start-Process -FilePath $vanillaUrl
        $clock = [System.Diagnostics.Stopwatch]::StartNew()
        $seen = New-Object System.Collections.Generic.HashSet[int]
        $notice = $null
        # Until the second click's notice shows, or 75 s. A run where every 626 exits has lost the second link.
        while ($clock.Elapsed.TotalSeconds -lt 75 -and -not $notice) {
            foreach ($a in @(Get-Apps)) { [void]$seen.Add($a.Id) }
            $root = Get-AppRoot
            if ($root) { $n = Find-ById (Get-Tree $root) 'ActivationNotice'; if ($n) { $notice = Get-Text $n } }
            if (-not $notice) { Start-Sleep -Milliseconds 400 }
        }
        $s = Get-FixtureState
        Assert-True ($null -ne $notice) "no notice from the second click after 75 s (a lost link, or both ran silently); apps left: $(@(Get-Apps).Count); state $($s.Text)"
        $busy = Get-AppString 'MainVm_BusyWait'
        $running = (Get-AppString 'MainVm_GameRunningNothingMoved') -f $fxName
        Assert-True ($notice -ne $busy) "the second click was refused as busy ('$notice'); state $($s.Text)"
        Assert-True ($notice -eq $running) "unexpected notice '$notice'; expected '$running'"
        Assert-True ($null -ne (Test-ModalOpen (Get-AppRoot))) 'the notice is not a modal on screen'
        Assert-Vanilla $s 'double click'
        Assert-True ($s.StashNames.Count -eq 3) "the stash names $($s.StashNames.Count) mods, expected 3 (a second step-aside would have emptied it)"
        Assert-OneFixtureStart 'double click'
        Assert-LogClean $mark
        "two links 200 ms apart, $($seen.Count) 626 process(es) seen, one step-aside (stash names 3, 3 held), one fixture exe, the second click found the game running ('$notice')"
    }

    Write-Host ''
    Write-Host '  -- an icon file --' -ForegroundColor White

    Case 'icon-file-vanilla-then-modded' 'Icon file' {
        Reset-FixtureFiles
        $vf = Write-IconFile "Icon Smoke Fixture (vanilla).url" $script:FxId 'vanilla' $fxExe
        $mf = Write-IconFile "Icon Smoke Fixture (modded).url"  $script:FxId 'modded'  $fxExe
        $mark = Get-LogLength
        $r1 = Invoke-Link $vf
        Assert-ColdDone $r1 'vanilla icon'
        Assert-Vanilla (Get-FixtureState) 'vanilla icon'
        Assert-OneFixtureStart 'vanilla icon'
        Stop-FixtureProcs
        $r2 = Invoke-Link $mf
        Assert-ColdDone $r2 'modded icon'
        $s = Get-FixtureState
        Assert-Modded $s 'modded icon'
        Assert-OneFixtureStart 'modded icon'
        Assert-LogClean $mark
        "Start-Process on the .url: vanilla then modded, no window, exited in $($r1.Seconds) s and $($r2.Seconds) s, mods away then back"
    }

    Write-Host ''
    Write-Host '  -- the ban-risk gate --' -ForegroundColor White

    Case 'cold-ban-risk-not-acknowledged' 'Ban-risk gate' {
        # The fixture's own entry names a game the compiled floor marks high risk (BanRiskCatalog.FloorById). No real
        # game, the shipped catalog or the feed cache is touched.
        Reset-FixtureFiles
        $null = Invoke-Link $vanillaUrl                 # set-up: step aside, so a modded request turns mods on
        Stop-FixtureProcs
        Assert-Vanilla (Get-FixtureState) 'set-up step-aside'
        Set-FixtureManifestId 'madden-nfl-27'
        $before = Get-FixtureState
        $r = Invoke-Link $moddedUrl
        Assert-True $r.WindowSeen "no window for a ban-risk enable (waited $($r.Seconds) s)"
        $root = $null
        Wait-Until { $script:root2 = Get-AppRoot; [bool]$script:root2 } 30 'the window root'
        $root = $script:root2
        $title = (Get-AppString 'Main_EnableModsOn') -f $fxName
        $dlg = Get-ContentDialog $root $title -ButtonName (Get-AppString 'Main_Cancel') -TimeoutSec 40
        Assert-True ($null -ne $dlg) "the gate dialog '$title' did not show"
        Assert-True ($null -ne (Find-ById (Get-Tree $root) 'HomeButton')) 'the window is not on the game view (no HomeButton)'
        Assert-True ($null -ne (Test-ModalOpen $root)) 'Test-ModalOpen sees no modal'
        $cancel = @(Get-Tree $dlg | Where-Object { try { $_.Current.Name -eq (Get-AppString 'Main_Cancel') } catch { $false } })[0]
        Invoke-Node $cancel
        Start-Sleep -Seconds 3
        $root = Get-AppRoot
        Assert-True ($null -eq (Test-ModalOpen $root)) 'a modal is still open after Cancel'
        $after = Get-FixtureState
        Assert-True ($after.Text -eq $before.Text) "files moved: before $($before.Text), after $($after.Text)"
        Assert-True ($after.Running -eq 0) 'a fixture exe started after Cancel'
        Assert-Vanilla $after 'after Cancel'
        Set-FixtureManifestId $null
        "window opened to the game view, gate '$title' showed, Cancel left the stash and mods as they were, no game started"
    }
    Set-FixtureManifestId $null

    Write-Host ''
    Write-Host '  -- warm requests (626 already running) --' -ForegroundColor White

    Case 'warm-close-to-tray-off' 'Warm' {
        Reset-FixtureFiles
        $mark = Get-LogLength
        $app = Start-Warm626 $false
        $root = Get-AppRoot
        $root.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState([System.Windows.Automation.WindowVisualState]::Minimized)
        Start-Sleep -Milliseconds 800
        Start-Process -FilePath $vanillaUrl
        Wait-Until { (Get-FixtureState).HasStash } 45 'the step-aside'
        Wait-Until { (Get-FixtureState).Running -ge 1 } 30 'the fixture exe'
        Wait-Until { @(Get-Apps).Count -eq 1 } 20 'the redirecting launch to exit'
        $state = [string]$app.Id
        Assert-True ((Get-Apps | Select-Object -First 1).Id -eq $app.Id) 'the running 626 is not the one that was open'
        Assert-Vanilla (Get-FixtureState) 'warm, tray off'
        Assert-OneFixtureStart 'warm, tray off'
        $root = Get-AppRoot
        $vs = $root.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Current.WindowVisualState
        Assert-True ($vs -eq [System.Windows.Automation.WindowVisualState]::Minimized) "the window came forward (state $vs)"
        Assert-True (-not (Find-ById (Get-Tree $root) 'ActivationNotice')) 'an ActivationNotice showed'
        Assert-LogClean $mark
        "the open 626 (pid $state) ran it, no second process, window stayed minimized, no notice"
    }

    Case 'warm-close-to-tray-on-hidden' 'Warm' {
        Reset-FixtureFiles
        $mark = Get-LogLength
        $app = Start-Warm626 $true
        $root = Get-AppRoot
        $root.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()   # close to tray hides it
        Wait-Until { -not (Test-HasWindow $app) } 15 'the window to hide in the tray'
        Assert-True (-not $app.HasExited) 'closing the window quit 626 (close to tray did not hold)'
        Start-Process -FilePath $vanillaUrl
        Wait-Until { (Get-FixtureState).HasStash } 45 'the step-aside from the tray'
        Wait-Until { (Get-FixtureState).Running -ge 1 } 30 'the fixture exe'
        Wait-Until { @(Get-Apps).Count -eq 1 } 20 'the redirecting launch to exit'
        Assert-True ((Get-Apps | Select-Object -First 1).Id -eq $app.Id) 'the running 626 is not the one hidden in the tray'
        Assert-True (-not (Test-HasWindow $app)) 'the window came out of the tray'
        Assert-Vanilla (Get-FixtureState) 'warm, hidden in the tray'
        Assert-OneFixtureStart 'warm, hidden in the tray'
        Assert-LogClean $mark
        # Put it away through what the app supports: a plain relaunch brings the window back, Settings turns close to tray
        # off (the tray icon goes), and the window then closes for real.
        Start-Process -FilePath $Exe
        Wait-Until { Test-HasWindow $app } 20 'the tray window to return on a relaunch'
        $root = Get-AppRoot
        Invoke-Node (Find-ById (Get-Tree $root) 'SettingsButton')
        Wait-Until { [bool](Find-ById (Get-Tree $root) 'CloseToTrayCheck') } 15 'the Settings dialog'
        $box = Find-ById (Get-Tree $root) 'CloseToTrayCheck'
        if ((Get-ToggleState $box) -eq 'On') { Set-Toggle $box }
        Start-Sleep -Seconds 1
        Assert-True (Close-App $app 20) 'the tray 626 did not quit after close to tray was turned off in Settings'
        "the hidden 626 (pid $($app.Id)) ran it from the tray, no second process, window stayed hidden"
    }
}
finally {
    # ============================================================ give everything back
    Write-Host ''
    Write-Host '  -- putting everything back --' -ForegroundColor White
    try { Reset-AfterCase } catch { Write-Host "  !! $($_.Exception.Message)" -ForegroundColor Red }
    if (@(Get-Apps).Count -gt 0) { Write-Host '  !! a 626 is still running; files below may be rewritten by it' -ForegroundColor Red }

    # The registry key: gone if it was absent, the exported text again if it was there.
    try { [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($regKeyPath, $false) } catch {}
    if ($script:RegExisted) { & reg.exe import $regExport *> $null }
    $regAfterExport = Join-Path $OutDir 'mod626.reg.after'
    $regShaAfter = '(absent)'
    & reg.exe query "HKCU\$regKeyPath" *> $null
    if ($LASTEXITCODE -eq 0) { & reg.exe export "HKCU\$regKeyPath" $regAfterExport /y *> $null; $regShaAfter = Get-Sha $regAfterExport }

    # games.json takes the fixture registration and active game with it: the bytes come back whole.
    $script:Restore = @()
    foreach ($f in $script:Backups.Keys) {
        $b = $script:Backups[$f]
        try {
            if ($b.Existed) { [System.IO.File]::WriteAllBytes($f, $b.Bytes) }
            elseif (Test-Path -LiteralPath $f) { Remove-Item -LiteralPath $f -Force }
        } catch { Write-Host "  !! could not restore ${f}: $($_.Exception.Message)" -ForegroundColor Red }
        $after = Get-Sha $f
        $script:Restore += [pscustomobject]@{ File = (Split-Path $f -Leaf); Before = $b.Sha; After = $after; Same = ($b.Sha -eq $after) }
    }
    $script:Restore += [pscustomobject]@{ File = 'HKCU\Software\Classes\mod626'; Before = $script:RegShaBefore; After = $regShaAfter; Same = ($script:RegShaBefore -eq $regShaAfter) }

    # The fixture's files, inside OutDir only.
    try { if (Test-Path -LiteralPath $fx) { Remove-Item -LiteralPath $fx -Recurse -Force } } catch { Write-Host "  !! fixture folder not removed: $($_.Exception.Message)" -ForegroundColor Red }
    $stillRegistered = $false
    try { $stillRegistered = [bool]((Get-Content -LiteralPath $gamesJson -Raw | ConvertFrom-Json).games | Where-Object id -eq $script:FxId) } catch {}
    if ($script:FxId -and $stillRegistered) { Write-Host "  !! $($script:FxId) is still in games.json" -ForegroundColor Red }
}

# ================================================================ human-only
Write-Host ''
Write-Host '  -- not executable here --' -ForegroundColor White
HumanOnly 'velopack-round-trip' 'Install' 'Needs a Velopack install in a Sandbox or test account: the mod626 key points at current\ModManager.App.exe after install and is gone after uninstall. pending.md, "Desktop icons", step 2.'
HumanOnly 'store-build-argv' 'Install' 'Needs the sideloaded Store package: a mod626 link from Win+R starts the game or logs an activation line, and the HKCU hive is untouched. pending.md, "Desktop icons", step 3.'
HumanOnly 'dialog-icons-on-desktop' 'Dialog' 'The Make desktop icons dialog writes real .url files and the shell draws the game icon. This run wrote the same bytes by hand into a scratch folder; the dialog itself is not walked.'
HumanOnly 'tray-quit-menu' 'Warm' 'The tray icon menu has no UIA surface; the run closes a tray 626 by relaunching it, turning close to tray off and closing the window.'

# ================================================================ report
$pass = @($script:Results | Where-Object Status -eq 'PASS').Count
$fail = @($script:Results | Where-Object Status -eq 'FAIL').Count
$human = @($script:Results | Where-Object Status -eq 'NEEDS-HUMAN').Count
Write-Host ''
Write-Host '  restore receipts (SHA-256, after the restore; identical means byte for byte as it was before):' -ForegroundColor Cyan
foreach ($r in $script:Restore) { Write-Host ("   {0,-34} {1}  {2}" -f $r.File, $(if ($r.Same) { 'identical' } else { 'DIFFERENT' }), $r.After) -ForegroundColor $(if ($r.Same) { 'Green' } else { 'Red' }) }
if ($script:ForceStopped.Count -gt 0) {
    Write-Host '  626 processes stopped by id after a timeout:' -ForegroundColor Red
    $script:ForceStopped | ForEach-Object { Write-Host "   $_" -ForegroundColor Red }
}
$restoreBad = @($script:Restore | Where-Object { -not $_.Same }).Count
if ($fail -gt 0) {
    Write-Host '  FAILURES:' -ForegroundColor Red
    $script:Results | Where-Object Status -eq 'FAIL' | ForEach-Object { Write-Host "   $($_.Case): $($_.Detail)" -ForegroundColor Red }
}
Write-Host '  REQUIRE A HUMAN (not covered by any green above):' -ForegroundColor DarkYellow
$script:Results | Where-Object Status -eq 'NEEDS-HUMAN' | ForEach-Object { Write-Host "   $($_.Case) - $($_.Detail)" -ForegroundColor DarkYellow }
$script:Results | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $OutDir 'results.json') -Encoding UTF8
Write-Host "  results: $(Join-Path $OutDir 'results.json')" -ForegroundColor DarkGray
Write-Host ''
if ($fail -gt 0) { Write-Host ("  {0} FAILED" -f $fail) -ForegroundColor Red }
Write-Host '  ============================================' -ForegroundColor Cyan
Write-Host ("  {0} verified, {1} require a human" -f $pass, $human) -ForegroundColor Cyan
if ($fail -gt 0 -or $restoreBad -gt 0 -or $script:ForceStopped.Count -gt 0) { exit 1 }
