<#
.SYNOPSIS
  Is version X of 626 Mod Launcher live everywhere a person can get it? One command, plain HTTPS, no sign-in.

.DESCRIPTION
  Checks, for the version given:
    1. Store catalog   the public catalog serves a package of this version (what the Store actually hands out, not
                       Partner Center's "accepted", which can come first).
    2. Store arch      that package covers every architecture in -Architectures (x64 by default: the Store bundle is
                       x64 only today; pass -Architectures x64,arm64 once arm64 ships).
    3. GitHub Latest   the Latest release is this version's tag and is not a draft.
    4. Store-first     the Latest release is titled "... Live on the Microsoft Store", per the release practice.
    5. Velopack feed   releases.win.json on the Latest release carries a Full package of this version, so installed
                       Setup builds update to it.
    6. Setup link      the Setup.exe link in the README answers (HEAD only; nothing is downloaded).
    7. Privacy page    answers and still names the launcher.

  Exit code 0 when every check passes, 1 when any fails, 2 when the arguments are wrong.

.EXAMPLE
  pwsh scripts/verify-published.ps1 0.30.0
.EXAMPLE
  pwsh scripts/verify-published.ps1 v0.31.0 -Architectures x64,arm64
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)] [string] $Version,
    [string[]] $Architectures = @('x64'),
    [string] $StoreId = '9N53V6RRJK95',
    [string] $Repo = 'estevanhernandez-stack-ed/626-mod-launcher',
    [string] $SetupAsset = '626ModLauncher-win-Setup.exe',
    [string] $PrivacyUrl = 'https://626labs.dev/privacy.html'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# ---- the version, in each shape a channel uses ----
$v = $Version.Trim().TrimStart('v', 'V')
if ($v -notmatch '^\d+\.\d+\.\d+(\.\d+)?$') {
    Write-Host "Version must look like 0.31.0 or 0.31.0.0 (a leading v is fine). Got '$Version'." -ForegroundColor Red
    exit 2
}
# pwsh -File hands "x64,arm64" over as one string; split it either way.
$Architectures = @($Architectures | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
$parts = $v.Split('.')
$v3 = ($parts[0..2]) -join '.'                                   # Velopack packs three parts
$v4 = if ($parts.Count -eq 4) { $v } else { "$v.0" }             # the Store package is four
$tag = if ($parts.Count -eq 4 -and $parts[3] -ne '0') { "v$v" } else { "v$v3" }  # release.yml takes either

$results = [System.Collections.Generic.List[object]]::new()
function Add-Check([string] $Name, [bool] $Ok, [string] $Detail) {
    $results.Add([pscustomobject]@{ Check = $Name; Ok = $Ok; Detail = $Detail })
}
function Try-Check([string] $Name, [scriptblock] $Body) {
    try { & $Body }
    catch { Add-Check $Name $false ("request failed: " + $_.Exception.Message.Split([Environment]::NewLine)[0]) }
}

$headers = @{ 'User-Agent' = 'verify-published' }

# ---- 1 + 2: the Store's public catalog ----
Try-Check 'Store catalog' {
    $cat = Invoke-RestMethod -Headers $headers -Uri "https://displaycatalog.mp.microsoft.com/v7.0/products/${StoreId}?market=US&languages=en-US"
    $packages = @($cat.Product.DisplaySkuAvailabilities |
        ForEach-Object { $_.Sku.Properties.Packages } | Where-Object { $_ })
    $served = @($packages | ForEach-Object { $_.PackageFullName } | Sort-Object -Unique)
    $match = @($packages | Where-Object { $_.PackageFullName -like "*_${v4}_*" })
    if ($match.Count -gt 0) {
        Add-Check 'Store catalog' $true "serves $v4"
        $archs = @($match | ForEach-Object { $_.Architectures } | Where-Object { $_ } | Sort-Object -Unique)
        $missing = @($Architectures | Where-Object { $archs -notcontains $_ })
        Add-Check 'Store arch' ($missing.Count -eq 0) ($(if ($missing.Count -eq 0) { "covers $($Architectures -join ', ')" }
            else { "missing $($missing -join ', ') (package lists $($archs -join ', '))" }))
    } else {
        Add-Check 'Store catalog' $false "not serving $v4; serves $(if ($served) { $served -join ', ' } else { 'nothing' })"
        Add-Check 'Store arch' $false 'no package of this version to read'
    }
}

# ---- 3 + 4: GitHub's Latest release ----
Try-Check 'GitHub Latest' {
    $latest = Invoke-RestMethod -Headers ($headers + @{ Accept = 'application/vnd.github+json' }) `
        -Uri "https://api.github.com/repos/$Repo/releases/latest"
    $isThis = $latest.tag_name -eq $tag -and -not $latest.draft
    Add-Check 'GitHub Latest' $isThis ($(if ($isThis) { "$tag is Latest" } else { "Latest is $($latest.tag_name), expected $tag" }))
    $storeFirst = $isThis -and $latest.name -like '*Live on the Microsoft Store*'
    Add-Check 'Store-first title' $storeFirst ($(if ($storeFirst) { "'$($latest.name)'" }
        elseif ($isThis) { "titled '$($latest.name)'; the GitHub Release goes out once the Store update is live" }
        else { 'Latest is not this version' }))
}

# ---- 5: the Velopack feed installed Setup builds read ----
Try-Check 'Velopack feed' {
    $feed = Invoke-RestMethod -Headers $headers -Uri "https://github.com/$Repo/releases/latest/download/releases.win.json"
    $full = @($feed.Assets | Where-Object { $_.Type -eq 'Full' } | ForEach-Object { $_.Version })
    $ok = $full -contains $v3
    Add-Check 'Velopack feed' $ok ($(if ($ok) { "Full $v3 in releases.win.json" } else { "Full packages: $($full -join ', ')" }))
}

# ---- 6: the Setup link the README points at, HEAD only ----
Try-Check 'Setup link' {
    $r = Invoke-WebRequest -Headers $headers -Method Head -MaximumRedirection 5 `
        -Uri "https://github.com/$Repo/releases/latest/download/$SetupAsset"
    Add-Check 'Setup link' ($r.StatusCode -eq 200) "HTTP $($r.StatusCode)"
}

# ---- 7: the privacy page the listing links to ----
Try-Check 'Privacy page' {
    $r = Invoke-WebRequest -Headers $headers -Uri $PrivacyUrl
    $names = $r.Content -match 'Mod Launcher'
    Add-Check 'Privacy page' ($r.StatusCode -eq 200 -and $names) ($(if ($names) { "HTTP $($r.StatusCode), names the launcher" }
        else { "HTTP $($r.StatusCode), no mention of the launcher" }))
}

# ---- report ----
$passed = @($results | Where-Object Ok).Count
Write-Host ""
Write-Host "626 Mod Launcher $v  ($tag, Store $v4, Velopack $v3)"
foreach ($r in $results) {
    $mark = if ($r.Ok) { 'PASS' } else { 'FAIL' }
    $color = if ($r.Ok) { 'Green' } else { 'Red' }
    Write-Host ("  {0}  {1,-18} {2}" -f $mark, $r.Check, $r.Detail) -ForegroundColor $color
}
Write-Host ""
Write-Host "$passed of $($results.Count) checks pass."
exit ($(if ($passed -eq $results.Count) { 0 } else { 1 }))
