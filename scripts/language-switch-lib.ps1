# L8a: helpers for driving and checking a live language switch. Dot-source after uia-lib.ps1.

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class L8aTrayWindows
{
    private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    public static int Count(int pid, string className)
    {
        var n = 0;
        EnumWindows((h, l) =>
        {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p == (uint)pid)
            {
                var sb = new StringBuilder(256);
                GetClassName(h, sb, 256);
                if (sb.ToString() == className) n++;
            }
            return true;
        }, IntPtr.Zero);
        return n;
    }
}
'@

$script:SettingsPath = Join-Path $env:APPDATA 'ModManagerBuilder\app-settings.json'
$script:GamesPath = Join-Path $env:APPDATA 'ModManagerBuilder\games.json'

function Get-TrayWindowCount([int]$ProcessId) {
    # TrayIcon makes one hidden top-level window of this class per icon (src/ModManager.App/Services/TrayIcon.cs).
    [L8aTrayWindows]::Count($ProcessId, 'ModManager.App.TrayIcon')
}

function Get-ReswValue([string]$Culture, [string]$Key) {
    $file = Join-Path $PSScriptRoot "..\src\ModManager.App\Strings\$Culture\Resources.resw"
    $node = ([xml](Get-Content -LiteralPath $file -Raw -Encoding UTF8)).root.data | Where-Object { $_.name -eq $Key } | Select-Object -First 1
    if (-not $node) { throw "no key $Key in $Culture" }
    return [string]$node.value
}

function Save-SettingsFile([string]$To) {
    if (Test-Path -LiteralPath $script:SettingsPath) { Copy-Item -LiteralPath $script:SettingsPath -Destination $To -Force; return $true }
    return $false
}

function Restore-SettingsFile([string]$From, [bool]$Existed) {
    # Put the person's settings back as they were: the run changed language and closeToTray. Temp then move.
    if ($Existed) {
        $tmp = "$($script:SettingsPath).l8a-tmp"
        Copy-Item -LiteralPath $From -Destination $tmp -Force
        Move-Item -LiteralPath $tmp -Destination $script:SettingsPath -Force
    }
    elseif (Test-Path -LiteralPath $script:SettingsPath) { Remove-Item -LiteralPath $script:SettingsPath -Force }
}

function Get-Sha256([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { return $null }
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}

function Send-ProbeAction([string]$ProbeFolder, [string]$Action) {
    $tmp = Join-Path $ProbeFolder 'request.tmp'
    [System.IO.File]::WriteAllText($tmp, "{ `"action`": `"$Action`" }", (New-Object System.Text.UTF8Encoding($false)))
    Move-Item -LiteralPath $tmp -Destination (Join-Path $ProbeFolder 'request.json') -Force
}

function Wait-For([scriptblock]$Test, [int]$TimeoutSec = 20) {
    $end = (Get-Date).AddSeconds($TimeoutSec)
    while ((Get-Date) -lt $end) { $v = & $Test; if ($v) { return $v }; Start-Sleep -Milliseconds 300 }
    return $null
}

function Open-Settings($Root) {
    Invoke-Node (Find-ById (Get-Tree $Root) 'SettingsButton')
    if (-not (Wait-For { Test-ModalOpen -Root $Root })) { throw 'Settings did not open' }
}

function Select-Language($Root, [string]$Tag) {
    $box = Wait-For { Find-ById (Get-Tree $Root) 'SettingsLanguage' }
    if (-not $box) { throw 'SettingsLanguage not found' }
    Expand-Node $box; Wait-Idle 800
    $p = $box.GetCurrentPattern([System.Windows.Automation.ItemContainerPattern]::Pattern)
    $item = $p.FindItemByProperty($null, [System.Windows.Automation.AutomationElement]::AutomationIdProperty, "SettingsLanguageItem.$Tag")
    if (-not $item) { throw "no language item $Tag" }
    Select-Realized $item
}

function Switch-Language($Process, $Root, [string]$Tag) {
    # Pick through the picker, then wait for the new window: a new handle, and Settings reopened on it.
    $old = $Process.MainWindowHandle
    Select-Language $Root $Tag
    $hwnd = Wait-For { $Process.Refresh(); if ($Process.MainWindowHandle -ne 0 -and $Process.MainWindowHandle -ne $old) { $Process.MainWindowHandle } } 30
    if (-not $hwnd) { throw "no new window after picking $Tag" }
    $root = [System.Windows.Automation.AutomationElement]::FromHandle([IntPtr]$hwnd)
    if (-not (Wait-For { Test-ModalOpen -Root $root } 20)) { throw "Settings did not reopen after picking $Tag" }
    return $root
}

# ---- -Extended helpers (L8a Task 11) ----

function Get-ReswTable([string]$Culture) {
    $file = Join-Path $PSScriptRoot "..\src\ModManager.App\Strings\$Culture\Resources.resw"
    $t = @{}
    foreach ($d in ([xml](Get-Content -LiteralPath $file -Raw -Encoding UTF8)).root.data) { $t[[string]$d.name] = [string]$d.value }
    return $t
}

function ConvertTo-TemplateRegex([string]$Value) {
    # "{0} von {1} aktiviert" -> a regex where each hole matches any text. Null when the value is too short to tell
    # one language from another once its holes are gone.
    $literal = [regex]::Replace($Value, '\{\d+(:[^}]*)?\}', '')
    if ($literal.Trim().Length -lt 6) { return $null }
    $escaped = [regex]::Escape($Value)
    return [regex]::Replace($escaped, '\\\{\d+(:[^}]*)?}', '.+?')
}

function Test-StatusLanguage([string]$Text, [string]$Culture) {
    # Which language a status line is in, from the tables: the keys whose $Culture template matches it, and the keys
    # whose English template matches it, over keys whose two values differ. A line in $Culture matches at least one of
    # the first and none of the second.
    $en = Get-ReswTable 'en-US'; $tr = Get-ReswTable $Culture
    $hitTr = [System.Collections.Generic.List[string]]::new(); $hitEn = [System.Collections.Generic.List[string]]::new()
    foreach ($k in $tr.Keys) {
        if (-not $en.ContainsKey($k) -or $en[$k] -ceq $tr[$k]) { continue }
        $rt = ConvertTo-TemplateRegex $tr[$k]; $re = ConvertTo-TemplateRegex $en[$k]
        if ($rt -and [regex]::IsMatch($Text, $rt)) { $hitTr.Add($k) }
        if ($re -and [regex]::IsMatch($Text, $re)) { $hitEn.Add($k) }
    }
    return [pscustomobject]@{ InCulture = @($hitTr); InEnglish = @($hitEn) }
}

function Resolve-WindowsLanguage([string[]]$Available) {
    # UiLanguage.Resolve(null, Windows languages, available), in PowerShell: the first Windows language whose culture
    # chain meets an available tag's chain, else en-US. A chain with a script subtag drops its bare language.
    function Chain([string]$Tag) {
        $names = [System.Collections.Generic.List[string]]::new()
        try { $c = [System.Globalization.CultureInfo]::GetCultureInfo($Tag) } catch { return @() }
        while ($c.Name) { $names.Add($c.Name); $c = $c.Parent }
        if (@($names | Where-Object { $_.Split('-') | Where-Object { $_.Length -eq 4 -and $_ -match '^[A-Za-z]+$' } }).Count -gt 0) {
            $names.RemoveAt($names.Count - 1)
        }
        return @($names)
    }
    $windows = @()
    try { $windows = @((Get-WinUserLanguageList).LanguageTag) } catch { $windows = @((Get-UICulture).Name) }
    foreach ($w in $windows) {
        foreach ($n in (Chain $w)) {
            foreach ($a in $Available) { if ((Chain $a) -contains $n) { return $a } }
        }
    }
    return 'en-US'
}

function Get-TableCultures([string]$ExeDir) {
    # LanguageApply.Available() in a Debug build: en-US, then every folder beside the exe holding the Core satellite.
    $rest = Get-ChildItem -LiteralPath $ExeDir -Directory |
        Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'ModManager.Core.resources.dll') } |
        ForEach-Object { $_.Name } | Where-Object { $_ -ne 'en-US' } | Sort-Object -CaseSensitive
    return @('en-US') + @($rest)
}

function Get-StatusAfter($Root, [string]$Before, [int]$TimeoutSec = 60) {
    # The status line once it has changed from $Before and then held still for 2 seconds; $null if it never changed.
    $end = (Get-Date).AddSeconds($TimeoutSec); $last = $null; $since = Get-Date
    while ((Get-Date) -lt $end) {
        $now = Get-Text (Find-ById (Get-Tree $Root) 'AppStatusText')
        if ($now -ne $last) { $last = $now; $since = Get-Date }
        elseif ($now -and $now -ne $Before -and ((Get-Date) - $since).TotalSeconds -ge 2) { return $now }
        Start-Sleep -Milliseconds 400
    }
    return $null
}

function Get-ExpandedChipId($Root) {
    # The expanded chip is the one whose name (its detail sentence) is the detail row's text.
    $tree = Get-Tree $Root
    $detail = Get-Text (Find-ById $tree 'StateChipDetail')
    if (-not $detail) { return $null }
    $chip = Find-AllByIdPrefix $tree 'StateChip.' | Where-Object { try { $_.Current.Name -eq $detail } catch { $false } } | Select-Object -First 1
    if ($chip) { return $chip.Current.AutomationId }
    return $null
}
