<#
.SYNOPSIS
    A UIA text walk of one App surface: one line per element, in tree order.

.DESCRIPTION
    Generalized from walk-settings-text.ps1. Taken before L5 moves a surface's words, and again after, so
    the two files can be diffed byte for byte. Line shape: ControlType<TAB>AutomationId<TAB>Name<TAB>Value<TAB>HelpText.
    Value comes from ValuePattern, else (ComboBox) the shut selection from SelectionPattern. A ComboBox also
    gets one ComboBoxOption line per item through ItemContainerPattern. Nothing is normalized but line endings (LF).

    How to open each surface read-only, and which cannot be, is in scripts/walk-surfaces.psd1. The walk
    refuses a surface marked none or shell (exit 2) and says why.

    Settings keeps its exact behavior: its restore and leftover groups are read by a scroll fixpoint and written
    sorted. A window or overlay surface is virtualized too, so its whole subtree is read the same way: scroll every
    realised element into view (re-reading only that element's parent), for the realised items of a virtualized list, until a pass finds nothing new, then write the distinct lines sorted ordinally.
    A dialog surface is written in tree order. Every scroll goes back to the top in the finally.

    Known limit: a window walk reads whatever tooltip the last pressed control left on screen (a Text and a
    ToolTip line). Walk window surfaces from a fresh launch, or the tooltip lines differ between two walks.

    A finally block closes whatever the walk opened, then checks no modal stays open. An element that cannot be
    read is counted, the count goes to stderr, and the run fails. Exit 0 on success, 1 on failure, 2 on a
    surface that cannot be walked read-only.

.PARAMETER Surface
    A key of the surface table (the XAML file name without extension, for example SettingsDialog).

.PARAMETER Out
    File to write.
#>
param([Parameter(Mandatory)][string]$Surface, [Parameter(Mandatory)][string]$Out)

. "$PSScriptRoot/uia-lib.ps1"
$ErrorActionPreference = 'Stop'

$table = Import-PowerShellDataFile "$PSScriptRoot/walk-surfaces.psd1"
if (-not $table.ContainsKey($Surface)) {
    Write-Host "FAILED: unknown surface '$Surface'. Known: $(($table.Keys | Sort-Object) -join ', ')"
    exit 1
}
$spec = $table[$Surface]
if ($spec.Kind -in @('none', 'shell')) {
    Write-Host "NOT WALKABLE read-only: $Surface ($($spec.File)): $($spec.Reason)"
    exit 2
}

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

function Close-Dialog {
    param($Root, [string]$TitleLike, [string]$ButtonName)
    $dlg = Get-ContentDialog -Root $Root -TitleLike $TitleLike -ButtonName $ButtonName -TimeoutSec 3
    if ($null -eq $dlg) { return }
    $btn = Get-Subtree $dlg | Where-Object {
        try { $_.Current.Name -eq $ButtonName -and $_.Current.ControlType.ProgrammaticName -eq 'ControlType.Button' } catch { $false }
    } | Select-Object -First 1
    if ($null -eq $btn) { throw "$TitleLike is open but its $ButtonName button was not found" }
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
    # the fixpoint loop reads again. $GetGroup returns the group's element, or $null.
    param([scriptblock]$GetGroup)
    $g = & $GetGroup
    if ($null -eq $g) { return @{ El = $null; Lines = @(); Els = @() } }
    $els = @(Get-Subtree $g)
    $lines = @()
    foreach ($e in $els) { try { $lines += (Format-Line $e) } catch { } }
    return @{ El = $g; Lines = $lines; Els = $els }
}

function Read-RepeaterGroup {
    param([scriptblock]$GetGroup, [string]$Label, [switch]$Local)
    $acc = @{}
    $grew = $true
    for ($pass = 0; $pass -lt 12 -and $grew; $pass++) {
        $grew = $false
        $snap = Get-GroupLines $GetGroup
        if ($null -eq $snap.El) { throw "group $Label not found" }
        $targets = @($snap.Els)
        if ($Local) {
            # Only the realised items of a virtualized list move when scrolled; the rest of a window is static.
            $targets = @($targets | Where-Object {
                try { $_.GetCurrentPropertyValue([System.Windows.Automation.AutomationElement]::IsVirtualizedItemPatternAvailableProperty) } catch { $false }
            })
        }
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
                    if ($Local) {
                        # A whole window is too big to re-read per scroll: re-read only the scrolled element's
                        # parent, where recycled and newly realised siblings appear.
                        $par = $script:Walker.GetParent($e)
                        $pl = @()
                        foreach ($x in (Get-Subtree $par)) { try { $pl += (Format-Line $x) } catch { } }
                        Merge $pl
                    }
                    else { Merge (Get-GroupLines $GetGroup).Lines }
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

function Wait-Built {
    # Let the surface finish building: read until the element count holds for two reads.
    param($El, [int]$Min = 50)
    $last = -1; $stable = 0
    for ($i = 0; $i -lt 30 -and $stable -lt 2; $i++) {
        $n = (Get-Subtree $El).Count
        if ($n -eq $last -and $n -gt $Min) { $stable++ } else { $stable = 0 }
        $last = $n
        Start-Sleep -Milliseconds 700
    }
}

function Read-TreeOrder {
    param($El)
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($e in (Get-Subtree $El)) {
        try {
            if ($Unstable -contains $e.Current.AutomationId) { continue }
            $lines.Add((Format-Line $e))
            foreach ($o in (Get-OptionLines $e)) { $lines.Add($o) }
        } catch { $script:Skipped++ }
    }
    return $lines
}

$code = 1
$root = Get-AppRoot
if ($null -eq $root) { Write-Error 'ModManager.App is not running'; exit 1 }

$kind = $spec.Kind
$opened = $false      # something this script pressed and must undo
$dlg = $null
try {
    if ($null -ne (Test-ModalOpen -Root $root)) { throw "a modal is already open ('$(Test-ModalOpen -Root $root)')" }
    $t = Get-Tree $root
    $lines = New-Object System.Collections.Generic.List[string]

    if ($kind -eq 'settings') {
        $gear = Find-ById $t 'SettingsButton'
        if ($null -eq $gear) { throw 'SettingsButton not found: is the library shown?' }
        Invoke-Node $gear
        $opened = $true
        Wait-Idle 2500

        $dlg = Get-ContentDialog -Root $root -TitleLike 'Settings' -ButtonName 'Close' -TimeoutSec 10
        if ($null -eq $dlg) { throw 'Settings dialog did not open' }
        Wait-Built $dlg

        $curGroup = ''
        foreach ($e in (Get-Subtree $dlg)) {
            try {
                $id = $e.Current.AutomationId
                if ($Unstable -contains $id) { continue }
                if ($id -match '^SettingsGroup\.' -or $id -eq 'SettingsFooter') {
                    $curGroup = $id; $lines.Add((Format-Line $e))
                    if ($RepeaterGroups -contains $id) {
                        $gid = $id
                        $getGroup = { Find-ById (Get-Subtree $dlg) $gid }.GetNewClosure()
                        foreach ($l in (Read-RepeaterGroup $getGroup $id)) { $lines.Add($l) }
                    }
                    continue
                }
                if ($RepeaterGroups -contains $curGroup) { continue }   # read by Read-RepeaterGroup
                $lines.Add((Format-Line $e))
                foreach ($o in (Get-OptionLines $e)) { $lines.Add($o) }
            } catch { $script:Skipped++ }
        }
    }
    elseif ($kind -eq 'dialog') {
        $btn = Find-ById $t $spec.Opener
        if ($null -eq $btn) { throw "$($spec.Opener) not found: is the right view shown?" }
        Invoke-Node $btn
        $opened = $true
        Wait-Idle 2500
        $dlg = Get-ContentDialog -Root $root -TitleLike $spec.TitleLike -ButtonName $spec.CloseName -TimeoutSec 10
        if ($null -eq $dlg) { throw "$Surface did not open" }
        Wait-Built $dlg 10
        foreach ($l in (Read-TreeOrder $dlg)) { $lines.Add($l) }
    }
    else {
        # window or overlay: the app root, read through the scroll fixpoint.
        if ($kind -eq 'overlay') {
            $btn = Find-ById $t $spec.Opener
            if ($null -eq $btn) { throw "$($spec.Opener) not found: is the right view shown?" }
            Invoke-Node $btn
            $opened = $true
            Wait-Idle 2000
        }
        $t = Get-Tree $root
        if ($null -eq (Find-ById $t $spec.Ready)) { throw "$($spec.Ready) not found: $Surface is not on screen" }
        Wait-Built $root 100
        $getGroup = { Get-AppRoot }
        foreach ($l in (Read-RepeaterGroup $getGroup $Surface -Local)) { $lines.Add($l) }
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
        if ($opened) {
            if ($kind -eq 'settings') {
                # Put the scroll back at the top, then close.
                try {
                    $top = Find-ById (Get-Subtree $dlg) 'SettingsGroup.appearance'
                    if ($null -ne $top) { $top.GetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern).ScrollIntoView() }
                } catch { }
                Close-Dialog -Root $root -TitleLike 'Settings' -ButtonName 'Close'
            }
            elseif ($kind -eq 'dialog') {
                Close-Dialog -Root $root -TitleLike $spec.TitleLike -ButtonName $spec.CloseName
            }
            elseif ($kind -eq 'overlay') {
                $b = Find-ById (Get-Tree $root) $spec.CloseId
                if ($null -ne $b) { Invoke-Node $b; Wait-Idle 1200 }
            }
        }
        if ($kind -in @('window', 'overlay')) {
            # A window walk scrolled the surface; scroll its first scrollable element home.
            try {
                $first = Get-Tree $root | Where-Object {
                    try { $_.GetCurrentPropertyValue([System.Windows.Automation.AutomationElement]::IsScrollItemPatternAvailableProperty) } catch { $false }
                } | Select-Object -First 1
                if ($null -ne $first) { $first.GetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern).ScrollIntoView() }
            } catch { }
        }
        $m = Test-ModalOpen -Root $root
        if ($m) { Write-Host "FAILED: a modal stays open ('$m')"; $code = 1 }
    } catch {
        Write-Host "FAILED closing ${Surface}: $($_.Exception.Message)"; $code = 1
    }
}
exit $code
