Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$root = [System.Windows.Automation.AutomationElement]::RootElement
function Find-ByName($scope, $name) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
    return $root.FindFirst($scope, $cond)
}
function Invoke-ByName($scope, $name) {
    $el = Find-ByName $scope $name
    if (-not $el) { throw "não achei: $name" }
    $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

Start-Sleep -Milliseconds 600
Invoke-ByName ([System.Windows.Automation.TreeScope]::Descendants) 'Escolher pasta'
Start-Sleep -Milliseconds 600

$dialog = Find-ByName ([System.Windows.Automation.TreeScope]::Descendants) 'Escolha a pasta para compartilhar'
if (-not $dialog) { Write-Output 'DIALOG_NOT_FOUND'; exit 1 }

$editCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)
$edit = $dialog.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $editCond)
if (-not $edit) { Write-Output 'EDIT_NOT_FOUND'; exit 1 }
$value = $edit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
$testFolder = 'D:\sistema\Users\night\Documents\Projeto Padrão\fastsend\test'
$value.SetValue($testFolder)
Write-Output ('SET_PATH=' + $value.Current.Value)

Invoke-ByName ([System.Windows.Automation.TreeScope]::Descendants) 'OK'
Start-Sleep -Milliseconds 600

Invoke-ByName ([System.Windows.Automation.TreeScope]::Descendants) 'Criar convite e começar a hospedar'
Start-Sleep -Seconds 3

$win = Find-ByName ([System.Windows.Automation.TreeScope]::Children) 'FastSend'
$edits = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, $editCond)
foreach ($e in $edits) {
    try {
        $v = $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
        if ($v) { Write-Output ('EDIT_VALUE=' + $v) }
    } catch { }
}

$proc = Get-Process FastSend -ErrorAction SilentlyContinue
Write-Output ('RESPONDING=' + $proc.Responding)
