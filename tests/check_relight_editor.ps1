# Run in Windows PowerShell against an open WinUI preview with ReLight enabled,
# its editor closed, the effects pane visible and native compatibility collapsed.
param([Parameter(Mandatory)][int]$AppProcessId)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$window = (Get-Process -Id $AppProcessId).MainWindowHandle
$root = [System.Windows.Automation.AutomationElement]::FromHandle($window)
$scope = [System.Windows.Automation.TreeScope]::Descendants
$id = [System.Windows.Automation.AutomationElement]::AutomationIdProperty
$name = [System.Windows.Automation.AutomationElement]::NameProperty
$open = 'OpenAddonEditor_MARTYSMODS_ReLight'
$close = 'CloseAddonEditor_MARTYSMODS_ReLight'

function Wait-Control($property, [string]$value) {
    $condition = [System.Windows.Automation.PropertyCondition]::new($property, $value)
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        $element = $root.FindFirst($scope, $condition)
        if ($null -ne $element) { return $element }
        Start-Sleep -Milliseconds 100
    } while ($timer.Elapsed.TotalSeconds -lt 10)
    throw "Timed out waiting for '$value' in WinUI process $AppProcessId."
}

function Select-Tab([string]$tabId) {
    (Wait-Control $id $tabId).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
}

function Invoke-Button([string]$buttonId) {
    (Wait-Control $id $buttonId).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

Select-Tab 'TabAddons'
foreach ($attempt in 1..2) {
    Invoke-Button $open
    $null = Wait-Control $name 'Light Management'
    Select-Tab 'TabEffects'
    Select-Tab 'TabAddons'
    $null = Wait-Control $name 'Light Management'
    Invoke-Button $close
    $null = Wait-Control $id $open
}
Write-Output 'PASS: ReLight controls appeared on open, tab return and reopen.'
