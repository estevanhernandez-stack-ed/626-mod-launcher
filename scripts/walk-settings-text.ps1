<#
.SYNOPSIS
    A UIA text walk of the Settings dialog: one line per element, in tree order.

.DESCRIPTION
    Taken before L3c moves a word, and again after, so the two files can be diffed byte for byte.
    Line shape: ControlType<TAB>AutomationId<TAB>Name<TAB>Value. Value comes from ValuePattern
    when the element has one, else it is empty. Nothing is normalized except line endings (LF).

    Needs the App running with the library shown. Opens Settings through SettingsButton, walks
    the dialog's subtree, then closes it with its Close button. Presses nothing else. A finally
    block closes Settings even when the walk throws, then checks that no modal stays open.

    Exit 0 on success, 1 on any failure.

.PARAMETER Out
    File to write.
#>
param([Parameter(Mandatory)][string]$Out)

. "$PSScriptRoot/uia-lib.ps1"
$ErrorActionPreference = 'Stop'

# Elements dropped because they change between runs. Add an AutomationId here only with a reason.
$Unstable = @()

function Get-Subtree {
    param($Root, [int]$Budget = 20000)
    $list = New-Object System.Collections.Generic.List[object]
    function Visit($el, $d) {
        if ($list.Count -ge $Budget -or $d -gt 40) { return }
        $c = $script:Walker.GetFirstChild($el)
        while ($null -ne $c -and $list.Count -lt $Budget) {
            $list.Add($c)
            Visit $c ($d + 1)
            try { $c = $script:Walker.GetNextSibling($c) } catch { break }
        }
    }
    Visit $Root 0
    return $list
}

function Close-Settings {
    param($Root)
    $dlg = Get-ContentDialog -Root $Root -TitleLike 'Settings' -ButtonName 'Close' -TimeoutSec 3
    if ($null -eq $dlg) { return }
    $btn = Get-Subtree $dlg | Where-Object {
        try { $_.Current.Name -eq 'Close' -and $_.Current.ControlType.ProgrammaticName -eq 'ControlType.Button' } catch { $false }
    } | Select-Object -First 1
    if ($null -eq $btn) { throw 'Settings is open but its Close button was not found' }
    Invoke-Node $btn
    Wait-Idle 1500
}

$code = 1
$root = Get-AppRoot
if ($null -eq $root) { Write-Error 'ModManager.App is not running'; exit 1 }

try {
    if ($null -ne (Test-ModalOpen -Root $root)) { throw "a modal is already open ('$(Test-ModalOpen -Root $root)')" }
    $t = Get-Tree $root
    $gear = Find-ById $t 'SettingsButton'
    if ($null -eq $gear) { throw 'SettingsButton not found: is the library shown?' }
    Invoke-Node $gear
    Wait-Idle 2500

    $dlg = Get-ContentDialog -Root $root -TitleLike 'Settings' -ButtonName 'Close' -TimeoutSec 10
    if ($null -eq $dlg) { throw 'Settings dialog did not open' }

    # Let the dialog finish building: read until the element count holds for two reads.
    $last = -1; $stable = 0
    for ($i = 0; $i -lt 30 -and $stable -lt 2; $i++) {
        $n = (Get-Subtree $dlg).Count
        if ($n -eq $last -and $n -gt 50) { $stable++ } else { $stable = 0 }
        $last = $n
        Start-Sleep -Milliseconds 700
    }

    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($e in (Get-Subtree $dlg)) {
        try {
            $c = $e.Current
            $id = $c.AutomationId
            if ($Unstable -contains $id) { continue }
            $val = ''
            $p = $null
            if ($e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$p)) {
                $val = [string]$p.Current.Value
            }
            $ct = $c.ControlType.ProgrammaticName -replace '^ControlType\.', ''
            # Tabs and newlines inside a field would break the line shape; escape them visibly.
            $f = @($ct, $id, $c.Name, $val) | ForEach-Object { ([string]$_) -replace "`r`n", '\n' -replace "`n", '\n' -replace "`r", '\n' -replace "`t", '\t' }
            $lines.Add(($f -join "`t"))
        } catch { }
    }

    $text = ($lines -join "`n") + "`n"
    [System.IO.File]::WriteAllText($Out, $text, (New-Object System.Text.UTF8Encoding($false)))
    $named = @($lines | Where-Object { ($_ -split "`t")[2] }).Count
    Write-Host "walked $($lines.Count) lines, $named with a Name -> $Out"
    $code = 0
}
catch {
    Write-Host "FAILED: $($_.Exception.Message)"
}
finally {
    try {
        Close-Settings -Root $root
        $m = Test-ModalOpen -Root $root
        if ($m) { Write-Host "FAILED: a modal stays open ('$m')"; $code = 1 }
    } catch {
        Write-Host "FAILED closing Settings: $($_.Exception.Message)"; $code = 1
    }
}
exit $code
