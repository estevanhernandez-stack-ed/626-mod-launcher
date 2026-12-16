<#
.SYNOPSIS
  Fails when the Store package does not carry exactly the UI languages 626 ships.
.DESCRIPTION
  Reads the package the Store receives: the newest *_Store.msixbundle, and the application package inside it.
  Two checks:
  1. The inner AppxManifest.xml declares exactly the csproj's ShippedUiLanguage items, as sets, ignoring case.
  2. For each shipped language other than en-US, the package holds Core's table (<lang>\ModManager.Core.resources.dll)
     and WinUI's own text (<Mui folder>\*.mui).

  Why the bundle and not bin\...\ForBundle\AppxManifest.xml: on 0.32.0.0 the ForBundle manifest declared all four
  languages while the bundling step split every language but en-US out of the application package, made no
  language pack, and shipped a package that declared en-US only and held no German, Russian or Chinese files.
  The old check read ForBundle and passed. L1 trap 1 (x-generate declaring a language too early) is still caught
  by check 1.

  No bundle is a failure, never a pass: a check with nothing to read would be vacuous.
.PARAMETER OutputRoot
  Where to look for the newest *_Store.msixbundle.
.PARAMETER BundlePath
  A bundle to check directly.
#>
param(
    [string]$OutputRoot = 'src/ModManager.App/AppPackages',
    [string]$BundlePath
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$repo = Split-Path -Parent $PSScriptRoot

if (-not $BundlePath) {
    $root = if ([System.IO.Path]::IsPathRooted($OutputRoot)) { $OutputRoot } else { Join-Path $repo $OutputRoot }
    $found = $null
    if (Test-Path $root) {
        $found = Get-ChildItem -Path $root -Recurse -Filter '*_Store.msixbundle' -File -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTimeUtc -Descending |
            Select-Object -First 1
    }
    if (-not $found) {
        Write-Host "no Store bundle found under $root; the check would be vacuous" -ForegroundColor Red
        exit 1
    }
    $BundlePath = $found.FullName
}
if (-not (Test-Path $BundlePath)) {
    Write-Host "bundle not found: $BundlePath" -ForegroundColor Red
    exit 1
}

$csprojXml = [xml](Get-Content -Raw (Join-Path $repo 'src/ModManager.App/ModManager.App.csproj'))
$languageNodes = @($csprojXml.SelectNodes("//*[local-name()='ShippedUiLanguage']"))
$shipped = @($languageNodes | ForEach-Object { $_.GetAttribute('Include') } | Where-Object { $_ } |
    ForEach-Object { $_.ToUpperInvariant() } | Sort-Object -Unique)

$failures = [System.Collections.Generic.List[string]]::new()
$bundle = [System.IO.Compression.ZipFile]::OpenRead($BundlePath)
try {
    $appEntries = @($bundle.Entries | Where-Object { $_.FullName -notmatch '/' -and $_.Name -match '(?i)\.msix$' })
    if ($appEntries.Count -ne 1) {
        Write-Host "expected one application package in the bundle, found $($appEntries.Count)" -ForegroundColor Red
        exit 1
    }
    $inner = [System.IO.Compression.ZipArchive]::new($appEntries[0].Open(), [System.IO.Compression.ZipArchiveMode]::Read)
    try {
        $manifestEntry = $inner.GetEntry('AppxManifest.xml')
        $reader = [System.IO.StreamReader]::new($manifestEntry.Open())
        try { $manifestXml = [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
        $declared = @($manifestXml.SelectNodes("//*[local-name()='Resource']") |
            ForEach-Object { $_.GetAttribute('Language') } | Where-Object { $_ } |
            ForEach-Object { $_.ToUpperInvariant() } | Sort-Object -Unique)

        Write-Host "bundle  : $BundlePath"
        Write-Host "package : $($appEntries[0].FullName)"
        Write-Host ("declared: " + ($declared -join ', '))
        Write-Host ("shipped : " + ($shipped -join ', '))
        if ($declared.Count -eq 0 -or $shipped.Count -eq 0 -or (Compare-Object $declared $shipped)) {
            $failures.Add('the package manifest does not declare exactly the shipped UI languages')
        }

        # Zip entry names use '/'; compare folders without case, as Windows does.
        $names = @($inner.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
        foreach ($node in $languageNodes) {
            $tag = $node.GetAttribute('Include')
            if ($tag -ieq 'en-US') { continue }
            $mui = $node.GetAttribute('Mui')
            if (-not $mui) { $mui = $tag }
            $core = "$tag/ModManager.Core.resources.dll"
            if (-not ($names | Where-Object { $_ -ieq $core })) {
                $failures.Add("$tag has no Core table in the package ($core)")
            }
            if (-not ($names | Where-Object { $_.StartsWith("$mui/", [System.StringComparison]::OrdinalIgnoreCase) -and $_ -match '(?i)\.mui$' })) {
                $failures.Add("$tag has no WinUI text in the package ($mui/*.mui)")
            }
        }
    } finally { $inner.Dispose() }
} finally { $bundle.Dispose() }

if ($failures.Count -gt 0) {
    foreach ($f in $failures) { Write-Host "MISMATCH: $f" -ForegroundColor Red }
    exit 1
}
Write-Host 'OK: the Store package declares and carries exactly the shipped UI languages.'
exit 0
