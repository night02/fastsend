Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public class UiFullMouse {
  public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc p, IntPtr l);
  [DllImport("user32.dll")] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
}
"@

# Usa somente o executável deste repositório, não outra instância de FastSend aberta.
$exe = Join-Path (Resolve-Path (Join-Path $PSScriptRoot '..')).Path 'dist\FastSend.exe'
$proc = Get-Process -Name FastSend -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -eq $exe } | Select-Object -First 1
if (-not $proc) { Write-Output 'DIST_PROCESS_NOT_FOUND'; exit 1 }

# Janelas modais não aparecem em RootElement.Children; enumera via Win32.
function Update-Windows {
    $script:windows = @()
    $cb = [UiFullMouse+EnumWindowsProc]{ param($h, $l)
        $ownerPid = 0
        [UiFullMouse]::GetWindowThreadProcessId($h, [ref]$ownerPid) | Out-Null
        if ($ownerPid -eq $script:proc.Id -and [UiFullMouse]::IsWindowVisible($h)) {
            $sb = New-Object System.Text.StringBuilder 512
            [UiFullMouse]::GetWindowText($h, $sb, 512) | Out-Null
            $title = $sb.ToString()
            if ($title) { $script:windows += [System.Windows.Automation.AutomationElement]::FromHandle($h) }
        }
        return $true
    }
    [UiFullMouse]::EnumWindows($cb, [IntPtr]::Zero) | Out-Null
}
function Find-ByName($scope, $name) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
    foreach ($w in $script:windows) {
        if ($scope -eq [System.Windows.Automation.TreeScope]::Children -and $w.Current.Name -eq $name) { return $w }
        $el = $w.FindFirst($scope, $cond)
        if ($el) { return $el }
    }
    return $null
}
function Click-Element($el) {
    $b = $el.Current.BoundingRectangle
    $x = [int]($b.Left + $b.Width / 2)
    $y = [int]($b.Top + $b.Height / 2)
    [UiFullMouse]::SetCursorPos($x, $y) | Out-Null
    [UiFullMouse]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    [UiFullMouse]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
}
function Invoke-ByName($scope, $name) {
    $el = Find-ByName $scope $name
    if (-not $el) { throw "não achei: $name" }
    Click-Element $el
}

Start-Sleep -Milliseconds 600
Update-Windows
[UiFullMouse]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
try { Invoke-ByName ([System.Windows.Automation.TreeScope]::Descendants) 'Transferências' } catch { }
Start-Sleep -Milliseconds 400
Invoke-ByName ([System.Windows.Automation.TreeScope]::Descendants) 'Escolher pasta'
Start-Sleep -Milliseconds 600

$dialog = Find-ByName ([System.Windows.Automation.TreeScope]::Descendants) 'Escolha a pasta para compartilhar'
if (-not $dialog) { Write-Output 'DIALOG_NOT_FOUND'; exit 1 }

$editCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)
$edit = $dialog.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $editCond)
if (-not $edit) { Write-Output 'EDIT_NOT_FOUND'; exit 1 }
$value = $edit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
$testFolder = (Resolve-Path $PSScriptRoot).Path
$value.SetValue($testFolder)
Write-Output ('SET_PATH=' + $value.Current.Value)

Invoke-ByName ([System.Windows.Automation.TreeScope]::Descendants) 'OK'
Start-Sleep -Seconds 3

Update-Windows
$win = Find-ByName ([System.Windows.Automation.TreeScope]::Children) 'FastSend'
if (-not $win) { Write-Output 'MAIN_WINDOW_NOT_FOUND'; exit 1 }
$edits = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, $editCond)
foreach ($e in $edits) {
    try {
        $v = $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
        if ($v) { Write-Output ('EDIT_VALUE=' + $v) }
    } catch { }
}

$proc.Refresh()
Write-Output ('RESPONDING=' + $proc.Responding)
