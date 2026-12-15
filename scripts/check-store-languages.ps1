<#
.SYNOPSIS
  Fails when the built Store manifest declares a UI language 626 does not ship (or omits one it does).
.DESCRIPTION
  L1 trap 1: x-generate declared German the moment one German key existed. The test suite pins the source lists
  (ShippedLanguagesAgreeTests); only the built package shows what the Store will be told. Compares the built
  manifest's Resource Language values with the csproj's ShippedUiLanguage items, as sets, ignoring case.
  No built manifest is a failure, never a pass: a check with nothing to read would be vacuous.
.PARAMETER OutputRoot
  Where to look for the newest built AppxManifest.xml whose path holds "Store" (any case).
.PARAMETER ManifestPath
  A manifest file to check directly.
#>
param(
    [string]$OutputRoot = 'src/ModManager.App/bin',
    [string]$ManifestPath
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot

if (-not $ManifestPath) {
    $root = if ([System.IO.Path]::IsPathRooted($OutputRoot)) { $OutputRoot } else { Join-Path $repo $OutputRoot }
    $found = $null
    if (Test-Path $root) {
        $found = Get-ChildItem -Path $root -Recurse -Filter AppxManifest.xml -File -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match '(?i)store' } |
            Sort-Object LastWriteTimeUtc -Descending |
            Select-Object -First 1
    }
    if (-not $found) {
        Write-Host "no built Store manifest found under $root; the check would be vacuous" -ForegroundColor Red
        exit 1
    }
    $ManifestPath = $found.FullName
}
if (-not (Test-Path $ManifestPath)) {
    Write-Host "manifest not found: $ManifestPath" -ForegroundColor Red
    exit 1
}

$manifestXml = [xml](Get-Content -Raw $ManifestPath)
$declared = @($manifestXml.SelectNodes("//*[local-name()='Resource']") |
    ForEach-Object { $_.GetAttribute('Language') } | Where-Object { $_ } | ForEach-Object { $_.ToUpperInvariant() } | Sort-Object -Unique)

$csprojXml = [xml](Get-Content -Raw (Join-Path $repo 'src/ModManager.App/ModManager.App.csproj'))
$shipped = @($csprojXml.SelectNodes("//*[local-name()='ShippedUiLanguage']") |
    ForEach-Object { $_.GetAttribute('Include') } | Where-Object { $_ } | ForEach-Object { $_.ToUpperInvariant() } | Sort-Object -Unique)

Write-Host "manifest: $ManifestPath"
Write-Host ("declared: " + ($declared -join ', '))
Write-Host ("shipped : " + ($shipped -join ', '))

if ($declared.Count -eq 0 -or $shipped.Count -eq 0 -or (Compare-Object $declared $shipped)) {
    Write-Host 'MISMATCH: the built manifest does not declare exactly the shipped UI languages.' -ForegroundColor Red
    exit 1
}
Write-Host 'OK: the built manifest declares exactly the shipped UI languages.'
exit 0
