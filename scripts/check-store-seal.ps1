<#
.SYNOPSIS
  Verifies the sealed Microsoft Store SKU: builds the STORE flavor and asserts the stripped surfaces
  are ABSENT from the produced binaries — not merely disabled. Run before any Store submission; wired
  into release-msstore.yml so the seal can't silently regress.

.DESCRIPTION
  STORE = the sealed core SKU (Configuration=Store leaves FULL undefined). Two things must be gone:
    - the off-Store plugin loader (PluginHost / PluginFeedSource / WirePluginFeed) — App-side #if FULL
    - the EAC-disable mechanism (AntiCheat.cs: the .626off bootstrapper swap + AntiCheatState) — Core #if FULL

  The check reads each produced dll as raw bytes and searches for each forbidden term in BOTH its UTF-8
  form (metadata type/member names) and its UTF-16LE form (string literals), via a Latin1 1:1 byte->char
  mapping so a native String.Contains does a fast exact byte-subsequence match.

  Exit 0 = sealed. Exit 1 = a forbidden symbol leaked into the Store build (or the build failed).
#>
param(
    [string]$Configuration = "Store",
    [string]$Platform = "x64",
    # Every build compiles Nexus in now, so the seal asserts it is actually THERE. The -p:StoreNexus
    # switch that once produced a Nexus-free variant is GONE - an unexercised build variant is exactly
    # how this repo shipped Nexus-free packages nobody intended. Kept as an escape hatch for scanning
    # an old artifact, not for producing one.
    [switch]$AllowNoNexus,
    # CI builds the versioned bundle first, then runs the seal with -SkipBuild to scan that exact output
    # (no redundant rebuild at a different version). Local runs omit it and build fresh.
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot

if (-not $SkipBuild) {
    Write-Host "Building STORE flavor ($Configuration/$Platform)..."
    dotnet build "$repo/src/ModManager.App/ModManager.App.csproj" -c $Configuration -p:Platform=$Platform --nologo | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Error "STORE build failed."; exit 1 }
}

$appDll = Get-ChildItem -Path "$repo/src/ModManager.App/bin/$Platform/$Configuration" -Recurse -Filter "ModManager.App.dll" -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $appDll) { Write-Error "Couldn't find the STORE build output (ModManager.App.dll)."; exit 1 }
$outDir = $appDll.DirectoryName

function Count-Symbol([string]$hay, [string]$term, [System.Text.Encoding]$latin1) {
    $n = 0
    foreach ($enc in @([System.Text.Encoding]::UTF8, [System.Text.Encoding]::Unicode)) {
        $needle = $latin1.GetString($enc.GetBytes($term))
        $n += ([regex]::Matches($hay, [regex]::Escape($needle))).Count
    }
    return $n
}

# A term leaks if it appears MORE often than the legitimate names that merely contain it as a substring.
#
# Why the subtraction exists: "PluginHost" is a substring of the CONTRACT interface IPluginHostServices,
# which the Store build legitimately ships — the host services that hand a mod source its HttpClient and
# perform authorized sends are shared by both SKUs. A plain substring match flagged that interface as if
# the loader itself had leaked. Subtracting the known-benign container keeps the original intent (the
# loader TYPE must not ship) without the false positive.
#
# This deliberately does NOT weaken the check: the loader is independently pinned by markers that cannot
# appear without it — its own private method (LoadVerified), the feed that downloads plugins
# (PluginFeedSource), the hot-load hook (WirePluginFeed), and AssemblyLoadContext, which IS the capability
# that makes runtime code loading possible at all. Any one of them appearing fails the seal.
function Test-SymbolPresent([string]$dllPath, [string]$term, [string[]]$benignContainers) {
    # ISO-8859-1 (28591) is a 1:1 byte<->char mapping available on both Windows PowerShell 5.1 and
    # pwsh 7 (unlike ::Latin1, which is .NET 5+ only), so matching becomes a fast exact byte search.
    $latin1 = [System.Text.Encoding]::GetEncoding(28591)
    $hay = $latin1.GetString([System.IO.File]::ReadAllBytes($dllPath))

    $hits = Count-Symbol $hay $term $latin1
    foreach ($b in $benignContainers) { $hits -= (Count-Symbol $hay $b $latin1) }
    return ($hits -gt 0)
}

$checks = @(
    @{ Dll = "ModManager.App.dll"
       # MODMANAGER_TEST_LOADER_VERDICT: the What broke smoke switch, read only under #if DEBUG.
       Terms = @("PluginFeedSource", "PluginHost", "WirePluginFeed", "LoadVerified", "AssemblyLoadContext", "MODMANAGER_TEST_LOADER_VERDICT")
       Benign = @{ "PluginHost" = @("IPluginHostServices") } },
    @{ Dll = "ModManager.Core.dll"; Terms = @(".626off", "AntiCheatState") }
)

$leaks = @()
foreach ($c in $checks) {
    $dll = Join-Path $outDir $c.Dll
    if (-not (Test-Path $dll)) { Write-Error "Missing $($c.Dll) in $outDir"; exit 1 }
    foreach ($t in $c.Terms) {
        $benign = @()
        if ($c.ContainsKey("Benign") -and $c.Benign.ContainsKey($t)) { $benign = $c.Benign[$t] }
        if (Test-SymbolPresent $dll $t $benign) { $leaks += "$($c.Dll): '$t'" }
    }
}

# ---------------------------------------------------------------------------------------------
# The other half of the seal: what must be PRESENT.
#
# This check only ever asserted absence, and a check that only asserts absence passes a build with
# nothing in it. That is not hypothetical - release-msstore.yml built `-c Store` without the
# then-required StoreNexus flag, so every package CI produced shipped with no Nexus source at all, and
# this script called it sealed each time. Absence-only is how you certify an empty box.
if (-not $AllowNoNexus) {
    $appDll = Join-Path $outDir "ModManager.App.dll"
    $latin1 = [System.Text.Encoding]::GetEncoding(28591)
    $hay = $latin1.GetString([System.IO.File]::ReadAllBytes($appDll))
    $missing = @()
    foreach ($needed in @("ModManager.Plugin.Nexus", "NexusPlugin", "BuiltInModSources")) {
        if ((Count-Symbol $hay $needed $latin1) -le 0) { $missing += $needed }
    }
    if ($missing.Count -gt 0) {
        Write-Host "STORE SEAL FAILED - Nexus is not compiled into the Store build:" -ForegroundColor Red
        $missing | ForEach-Object { Write-Host "  - missing '$_'" -ForegroundColor Red }
        Write-Host "  Build with -p:Configuration=Store (Nexus is on by default), or pass -AllowNoNexus" -ForegroundColor Red
        Write-Host "  if you meant to scan the legacy Nexus-free variant." -ForegroundColor Red
        exit 1
    }
}

# ---------------------------------------------------------------------------------------------
# The agent tool ships in the Store package (mcp\ModManager.Mcp.exe, a single-file bundle that carries
# its own copy of ModManager.Core). It must be the SEALED Core: no EAC-disable mechanism. Only Core's
# markers are searched - the bundled .NET runtime legitimately contains AssemblyLoadContext, so the
# App-side loader terms would be false positives here. The bundle stores assemblies uncompressed (never
# set EnableCompressionInSingleFile), which is what makes a byte search meaningful; the presence check
# below proves it found real content rather than passing on an unreadable blob.
$mcpExe = Join-Path $outDir "mcp\ModManager.Mcp.exe"
if (-not (Test-Path $mcpExe)) {
    Write-Host "STORE SEAL FAILED - the agent tool is missing from the Store build (mcp\ModManager.Mcp.exe)." -ForegroundColor Red
    exit 1
}
foreach ($t in @(".626off", "AntiCheatState")) {
    if (Test-SymbolPresent $mcpExe $t @()) { $leaks += "mcp\ModManager.Mcp.exe: '$t'" }
}
$latin1 = [System.Text.Encoding]::GetEncoding(28591)
$mcpHay = $latin1.GetString([System.IO.File]::ReadAllBytes($mcpExe))
foreach ($needed in @("ModManager.Core", "get_what_changed")) {
    if ((Count-Symbol $mcpHay $needed $latin1) -le 0) {
        Write-Host "STORE SEAL FAILED - the agent tool bundle doesn't contain '$needed'; the scan would be vacuous." -ForegroundColor Red
        exit 1
    }
}

if ($leaks.Count -gt 0) {
    Write-Host "STORE SEAL FAILED - forbidden symbols leaked into the Store build:" -ForegroundColor Red
    $leaks | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}

$nexusNote = if ($AllowNoNexus) { "Nexus not required (-AllowNoNexus)" } else { "Nexus compiled in" }
Write-Host "STORE seal OK - plugin loader + EAC-disable mechanism absent (app and agent tool); $nexusNote." -ForegroundColor Green
Write-Host "  scanned: $outDir" -ForegroundColor DarkGray
exit 0
