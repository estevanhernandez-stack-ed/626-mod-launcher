<#
.SYNOPSIS
    A UIA text walk of the Settings dialog: one line per element, in tree order.

.DESCRIPTION
    Taken before L3c moves a word, and again after, so the two files can be diffed byte for byte.
    Line shape: ControlType<TAB>AutomationId<TAB>Name<TAB>Value<TAB>HelpText. Value comes from
    ValuePattern when the element has one, else it is empty. A ComboBox also gets its shut
    selection (SelectionPattern) in Value when it has no ValuePattern, and one ComboBoxOption line
    per item read through ItemContainerPattern. Nothing is normalized except line endings (LF).

    The restore-point and leftover rows live in an ItemsRepeater that realises only what is on
    screen, and recycles containers, so tree order is not stable. For those two groups the script
    scrolls every realised element into view (ScrollItemPattern) until a pass finds nothing new,
    then writes the distinct lines sorted ordinally, each repeated as many times as the most that
    one snapshot held. The scroll goes back to the top in the finally.

    Needs the App running with the library shown. Opens Settings through SettingsButton, walks
    the dialog's subtree, then closes it with its Close button. Presses nothing else. A finally
    block closes Settings even when the walk throws, then checks that no modal stays open.

    An element that cannot be read is counted, the count goes to stderr, and the run fails.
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

$RepeaterGroups = @('SettingsGroup.restore', 'SettingsGroup.leftovers')
$script:Skipped = 0

function Format-Line {
    param($e)
    $c = $e.Current
    $val = ''
    $p = $null
    if ($e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$p)) {
        $val = [string]$p.Current.Value
    }
    elseif ($e.TryGetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern, [ref]$p)) {
        # Read shut. Never Select().
        $val = (@($p.Current.GetSelection() | ForEach-Object { $_.Current.Name }) -join ', ')
    }
    $ct = $c.ControlType.ProgrammaticName -replace '^ControlType\.', ''
    # Tabs and newlines inside a field would break the line shape; escape them visibly.
    $f = @($ct, $c.AutomationId, $c.Name, $val, $c.HelpText) | ForEach-Object {
        ([string]$_) -replace "`r`n", '\n' -replace "`n", '\n' -replace "`r", '\n' -replace "`t", '\t'
    }
    return ($f -join "`t")
}

function Get-OptionLines {
    # A ComboBox's items, in true order, through ItemContainerPattern: works shut, drives nothing.
    param($e)
    $out = @()
    $p = $null
    if ($e.Current.ControlType.ProgrammaticName -ne 'ControlType.ComboBox') { return $out }
    if (-not $e.TryGetCurrentPattern([System.Windows.Automation.ItemContainerPattern]::Pattern, [ref]$p)) { return $out }
    $cur = $null
    for ($i = 0; $i -lt 50; $i++) {
        $cur = $p.FindItemByProperty($cur, $null, $null)
        if ($null -eq $cur) { break }
        $nm = Get-ItemLabel $cur
        $out += ("ComboBoxOption`t{0}`t{1}`t`t" -f $e.Current.AutomationId, (([string]$nm) -replace "`t", '\t' -replace "`n", '\n'))
    }
    return $out
}

function Get-GroupLines {
    # One snapshot of a group's children. Unreadable children (recycled mid-read) are skipped here;
    # the fixpoint loop reads again.
    param($Dlg, $Id)
    $g = Find-ById (Get-Subtree $Dlg) $Id
    if ($null -eq $g) { return @{ El = $null; Lines = @(); Els = @() } }
    $els = @(Get-Subtree $g)
    $lines = @()
    foreach ($e in $els) { try { $lines += (Format-Line $e) } catch { } }
    return @{ El = $g; Lines = $lines; Els = $els }
}

function Read-RepeaterGroup {
    param($Dlg, $Id)
    $acc = @{}
    $grew = $true
    for ($pass = 0; $pass -lt 12 -and $grew; $pass++) {
        $grew = $false
        $snap = Get-GroupLines $Dlg $Id
        if ($null -eq $snap.El) { throw "group $Id not found" }
        $targets = @($snap.Els)
        function Merge($lines) {
            $n = @{}
            foreach ($l in $lines) { $n[$l] = 1 + [int]$n[$l] }
            foreach ($k in $n.Keys) {
                if (-not $acc.ContainsKey($k) -or $acc[$k] -lt $n[$k]) { $acc[$k] = $n[$k]; $script:grew2 = $true }
            }
        }
        $script:grew2 = $false
        Merge $snap.Lines
        foreach ($e in $targets) {
            try {
                $sp = $null
                if ($e.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern, [ref]$sp)) {
                    $sp.ScrollIntoView()
                    Start-Sleep -Milliseconds 250
                    Merge (Get-GroupLines $Dlg $Id).Lines
                }
            } catch { }
        }
        if ($script:grew2) { $grew = $true }
    }
    $keys = [string[]]@($acc.Keys)
    [array]::Sort($keys, [StringComparer]::Ordinal)
    $out = @()
    foreach ($k in $keys) { for ($i = 0; $i -lt $acc[$k]; $i++) { $out += $k } }
    return $out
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
    $curGroup = ''
    foreach ($e in (Get-Subtree $dlg)) {
        try {
            $id = $e.Current.AutomationId
            if ($Unstable -contains $id) { continue }
            if ($id -match '^SettingsGroup\.' -or $id -eq 'SettingsFooter') { $curGroup = $id; $lines.Add((Format-Line $e)); 
                if ($RepeaterGroups -contains $id) {
                    foreach ($l in (Read-RepeaterGroup $dlg $id)) { $lines.Add($l) }
                }
                continue
            }
            if ($RepeaterGroups -contains $curGroup) { continue }   # read by Read-RepeaterGroup
            $lines.Add((Format-Line $e))
            foreach ($o in (Get-OptionLines $e)) { $lines.Add($o) }
        } catch { $script:Skipped++ }
    }

    $text = ($lines -join "`n") + "`n"
    [System.IO.File]::WriteAllText($Out, $text, (New-Object System.Text.UTF8Encoding($false)))
    $named = @($lines | Where-Object { ($_ -split "`t")[2] }).Count
    Write-Host "walked $($lines.Count) lines, $named with a Name -> $Out"
    if ($script:Skipped -gt 0) {
        [Console]::Error.WriteLine("$($script:Skipped) element(s) could not be read and were skipped")
        throw "$($script:Skipped) element(s) skipped"
    }
    $code = 0
}
catch {
    Write-Host "FAILED: $($_.Exception.Message)"
}
finally {
    try {
        # Put the scroll back at the top, then close.
        try {
            $top = Find-ById (Get-Subtree $dlg) 'SettingsGroup.appearance'
            if ($null -ne $top) { $top.GetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern).ScrollIntoView() }
        } catch { }
        Close-Settings -Root $root
        $m = Test-ModalOpen -Root $root
        if ($m) { Write-Host "FAILED: a modal stays open ('$m')"; $code = 1 }
    } catch {
        Write-Host "FAILED closing Settings: $($_.Exception.Message)"; $code = 1
    }
}
exit $code
