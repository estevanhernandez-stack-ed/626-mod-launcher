<#
.SYNOPSIS
    Lands the WinUI writer's conversion manifest in 626's ledger and baseline, and reports what the writer staged.

.DESCRIPTION
    The writer (Vibe-Lingual's `extract` on a WinUI app) writes a manifest object:
    { schemaVersion, dryRun, resw, rows: [{ key, literal, file, line, kind, property }],
      staged: { total, byReason: { <reason>: n }, items: [{ file, line, kind, text, reason }] } }.

    Rows: each row becomes `Key<TAB>literal` in the App ledger (tests/ModManager.Tests/Text/app-conversion-ledger.txt),
    under a `# <file>` header, in manifest order. `literal` is the XAML attribute value as written (&amp; stays
    &amp;), which is what the ledger holds for a dotted key. `file` is relative to the repo root with forward
    slashes, the header form the ledger already uses. A file that already has a header gets its rows at the end of
    that section; a new file gets a new header block at the end of the ledger.

    Refusals, each exits 1 and writes nothing: a key repeated inside the manifest; a key already in the ledger with
    a different literal. A row already in the ledger with the same literal is skipped, which is what makes a second
    run on the same manifest a no-op. A manifest that is not the writer's object exits 2.

    Baseline: tests/ModManager.Tests/Text/app-xaml-prose-baseline.txt. With -BaselineCounts (a JSON object of
    file -> count, as text or as a file path) each named file's line is set, or removed at 0. Without it the script
    regenerates counts through XamlProseFenceTests with MMB_UPDATE_BASELINE=1 (the test writes the baseline it
    regenerates, so the real file is backed up first and restored in a finally), then copies only the manifest
    files' lines into -Baseline. -NoBaseline skips the step.

    Staged: printed, and written to -Report when given: the total, the count by reason, one line per site.
    Staged sites are never written to the ledger; they are hand-converted.

    Line endings of the ledger and the baseline are kept as they are. Files are written UTF-8 without BOM, through a
    temp file and a rename.

.PARAMETER Manifest
    The writer's manifest.
.PARAMETER Ledger
    The ledger to append to. Default: the real App ledger.
.PARAMETER Baseline
    The baseline to lower. Default: the real XAML baseline.
.PARAMETER Report
    Where to also write the staged report.
.PARAMETER BaselineCounts
    JSON object of file -> count, or the path of a file holding it.
.PARAMETER NoBaseline
    Do not touch the baseline.
#>
param(
    [Parameter(Mandatory)][string]$Manifest,
    [string]$Ledger,
    [string]$Baseline,
    [string]$Report,
    [string]$BaselineCounts,
    [switch]$NoBaseline
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$utf8 = [System.Text.UTF8Encoding]::new($false)
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$textDir = Join-Path $repo 'tests/ModManager.Tests/Text'
if (-not $Ledger) { $Ledger = Join-Path $textDir 'app-conversion-ledger.txt' }
if (-not $Baseline) { $Baseline = Join-Path $textDir 'app-xaml-prose-baseline.txt' }

function Stop-With([int]$Code, [string]$Message) {
    [Console]::Error.WriteLine($Message)
    exit $Code
}

function Write-Atomic([string]$Path, [string]$Text) {
    $tmp = "$Path.tmp-$([guid]::NewGuid().ToString('N'))"
    [System.IO.File]::WriteAllText($tmp, $Text, $utf8)
    Move-Item -LiteralPath $tmp -Destination $Path -Force
}

# Lines of a file, plus the line ending it uses (CRLF wins when present).
function Read-Lines([string]$Path) {
    $raw = if (Test-Path -LiteralPath $Path) { [System.IO.File]::ReadAllText($Path, $utf8) } else { '' }
    $eol = if ($raw.Contains("`r`n")) { "`r`n" } else { "`n" }
    $lines = [System.Collections.Generic.List[string]]::new()
    if ($raw.Length -gt 0) {
        foreach ($l in ($raw -replace "`r`n", "`n").Split("`n")) { $lines.Add($l) }
        if ($lines[$lines.Count - 1] -eq '') { $lines.RemoveAt($lines.Count - 1) }
    }
    return [pscustomobject]@{ Lines = $lines; Eol = $eol; Raw = $raw }
}

function Join-Lines($Lines, [string]$Eol) {
    if ($Lines.Count -eq 0) { return '' }
    return ($Lines -join $Eol) + $Eol
}

# ---- the manifest ----
if (-not (Test-Path -LiteralPath $Manifest)) { Stop-With 2 "Manifest not found: $Manifest" }
try { $m = [System.IO.File]::ReadAllText($Manifest, $utf8) | ConvertFrom-Json -AsHashtable }
catch { Stop-With 2 "Manifest is not valid JSON: $($_.Exception.Message)" }
if ($m -isnot [System.Collections.IDictionary] -or -not $m.ContainsKey('rows') -or -not $m.ContainsKey('staged')) {
    Stop-With 2 'Manifest is not the writer''s object: it needs "rows" and "staged" (a bare array is the old shape).'
}
if ($m['schemaVersion'] -ne 1) { Stop-With 2 "Manifest schemaVersion is '$($m['schemaVersion'])'; this script reads 1." }
$rows = @($m['rows'])
$staged = $m['staged']

# ---- the ledger rows ----
$seen = @{}
foreach ($r in $rows) {
    foreach ($f in 'key', 'literal', 'file') {
        if (-not $r.ContainsKey($f) -or [string]::IsNullOrEmpty([string]$r[$f])) { Stop-With 1 "A row has no ${f}: $($r | ConvertTo-Json -Compress)" }
    }
    if ($r['literal'].Contains("`t") -or $r['literal'].Contains("`n") -or $r['literal'].Contains("`r")) {
        Stop-With 1 "Row '$($r['key'])' has a tab or newline in its literal; the ledger line cannot hold it."
    }
    if ($seen.ContainsKey($r['key'])) { Stop-With 1 "Key repeated in the manifest: $($r['key'])" }
    $seen[$r['key']] = $true
}

$led = Read-Lines $Ledger
$have = @{}
foreach ($l in $led.Lines) {
    if ($l.Length -eq 0 -or $l.StartsWith('#')) { continue }
    $tab = $l.IndexOf("`t")
    if ($tab -lt 0) { continue }
    $have[$l.Substring(0, $tab)] = $l.Substring($tab + 1)
}

$fresh = [System.Collections.Generic.List[object]]::new()
foreach ($r in $rows) {
    if ($have.ContainsKey($r['key'])) {
        if ($have[$r['key']] -ceq $r['literal']) { continue }
        Stop-With 1 "Key already in the ledger with another literal: $($r['key']) (ledger: '$($have[$r['key']])', manifest: '$($r['literal'])')"
    }
    $fresh.Add($r)
}

$newLedger = [System.Collections.Generic.List[string]]::new($led.Lines)
$byFile = [ordered]@{}
foreach ($r in $fresh) {
    if (-not $byFile.Contains($r['file'])) { $byFile[$r['file']] = [System.Collections.Generic.List[string]]::new() }
    $byFile[$r['file']].Add("$($r['key'])`t$($r['literal'])")
}
foreach ($file in $byFile.Keys) {
    $header = "# $file"
    $at = $newLedger.IndexOf($header)
    if ($at -ge 0) {
        $end = $at + 1
        while ($end -lt $newLedger.Count -and -not $newLedger[$end].StartsWith('#')) { $end++ }
        while ($end -gt $at + 1 -and $newLedger[$end - 1].Length -eq 0) { $end-- }
        $newLedger.InsertRange($end, $byFile[$file])
    }
    else {
        $newLedger.Add($header)
        $newLedger.AddRange($byFile[$file])
    }
}

# ---- the baseline ----
$newBaselineText = $null
$baselineNote = 'baseline skipped'
if (-not $NoBaseline) {
    $counts = @{}
    $files = @($rows | ForEach-Object { $_['file'] } | Sort-Object -Unique)
    if ($BaselineCounts) {
        $json = if (Test-Path -LiteralPath $BaselineCounts) { [System.IO.File]::ReadAllText($BaselineCounts, $utf8) } else { $BaselineCounts }
        try { $given = $json | ConvertFrom-Json -AsHashtable } catch { Stop-With 2 "-BaselineCounts is not valid JSON: $($_.Exception.Message)" }
        foreach ($k in $given.Keys) { $counts[$k] = [int]$given[$k] }
    }
    else {
        # Regenerate in a scratch run. The fence test writes the file it regenerates, so back the real one up and
        # restore it whatever happens; only the manifest files' lines are read from the regenerated copy.
        $real = Join-Path $textDir 'app-xaml-prose-baseline.txt'
        $backup = Join-Path ([System.IO.Path]::GetTempPath()) "app-xaml-prose-baseline.$([guid]::NewGuid().ToString('N')).bak"
        Copy-Item -LiteralPath $real -Destination $backup
        $regen = $null
        try {
            $env:MMB_UPDATE_BASELINE = '1'
            Push-Location $repo
            & dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path dist/scratch-art-baseline `
                --filter 'FullyQualifiedName~XamlProseFenceTests.The_App_holds_exactly' | Out-Host
            $regen = Read-Lines $real
        }
        finally {
            Pop-Location
            Remove-Item Env:MMB_UPDATE_BASELINE -ErrorAction SilentlyContinue
            Copy-Item -LiteralPath $backup -Destination $real -Force
            Remove-Item -LiteralPath $backup -Force
        }
        $regenCounts = @{}
        foreach ($l in $regen.Lines) {
            if ($l.Length -eq 0) { continue }
            $p = $l.Split("`t")
            $regenCounts[$p[0]] = [int]$p[1]
        }
        foreach ($f in $files) { $counts[$f] = if ($regenCounts.ContainsKey($f)) { $regenCounts[$f] } else { 0 } }
    }

    $base = Read-Lines $Baseline
    $table = @{}
    foreach ($l in $base.Lines) {
        if ($l.Length -eq 0) { continue }
        $p = $l.Split("`t")
        $table[$p[0]] = [int]$p[1]
    }
    foreach ($k in $counts.Keys) {
        if ($counts[$k] -le 0) { $table.Remove($k) } else { $table[$k] = $counts[$k] }
    }
    $sorted = @($table.Keys | Sort-Object { $_ } -CaseSensitive | ForEach-Object { "$_`t$($table[$_])" })
    # Ordinal order, as XamlProseFenceTests writes it.
    $sorted = [string[]]$sorted
    [System.Array]::Sort($sorted, [System.StringComparer]::Ordinal)
    $text = Join-Lines $sorted $base.Eol
    if ($text -ne $base.Raw) { $newBaselineText = $text }
    $baselineNote = "baseline $($counts.Count) file(s) set"
}

# ---- the staged report ----
$rpt = [System.Collections.Generic.List[string]]::new()
$items = @($staged['items'])
$rpt.Add("Staged: $($items.Count) site(s) need a hand conversion.")
if ($staged.ContainsKey('byReason') -and $staged['byReason']) {
    foreach ($k in ($staged['byReason'].Keys | Sort-Object)) { $rpt.Add("  ${k}: $($staged['byReason'][$k])") }
}
foreach ($i in $items) { $rpt.Add("$($i['file']):$($i['line'])`t$($i['reason'])`t$($i['kind'])`t$($i['text'])") }

# ---- write, last, once everything has passed ----
$added = $fresh.Count
if ($added -gt 0) { Write-Atomic $Ledger (Join-Lines $newLedger $led.Eol) }
if ($null -ne $newBaselineText) { Write-Atomic $Baseline $newBaselineText }
if ($Report) { Write-Atomic $Report (($rpt -join "`n") + "`n") }

Write-Output "Ledger: $added row(s) added, $($rows.Count - $added) already there ($Ledger)."
Write-Output "Baseline: $baselineNote$(if ($null -ne $newBaselineText) { ', file changed' } else { ', no change' })."
$rpt | ForEach-Object { Write-Output $_ }
exit 0
