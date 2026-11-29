Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public class UiClickMouse {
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

# O diálogo modal é uma janela própria, mas o UIAutomation não o coloca em RootElement.Children.
# Enumera janelas via Win32 e converte o handle para AutomationElement.
function Get-TopWindows($procId) {
    $items = New-Object System.Collections.ArrayList
    $cb = [UiClickMouse+EnumWindowsProc]{ param($h, $l)
        $ownerPid = 0
        [UiClickMouse]::GetWindowThreadProcessId($h, [ref]$ownerPid) | Out-Null
        if ($ownerPid -eq $procId -and [UiClickMouse]::IsWindowVisible($h)) {
            $sb = New-Object System.Text.StringBuilder 512
            [UiClickMouse]::GetWindowText($h, $sb, 512) | Out-Null
            [void]$items.Add([pscustomobject]@{ Handle = $h; Name = $sb.ToString() })
        }
        return $true
    }
    [UiClickMouse]::EnumWindows($cb, [IntPtr]::Zero) | Out-Null
    return $items
}

function Click-Element($el) {
    $b = $el.Current.BoundingRectangle
    $x = [int]($b.Left + $b.Width / 2)
    $y = [int]($b.Top + $b.Height / 2)
    [UiClickMouse]::SetCursorPos($x, $y) | Out-Null
    [UiClickMouse]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    [UiClickMouse]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
}

# Usa somente o executável deste repositório, não outra instância de FastSend aberta.
$exe = Join-Path (Resolve-Path (Join-Path $PSScriptRoot '..')).Path 'dist\FastSend.exe'
$proc = Get-Process -Name FastSend -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -eq $exe } | Select-Object -First 1
if (-not $proc) { Write-Output 'DIST_PROCESS_NOT_FOUND'; exit 1 }

Start-Sleep -Milliseconds 800
$root = [System.Windows.Automation.AutomationElement]::RootElement
$topWindows = $root.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition)

$win = $null
foreach ($w in $topWindows) {
    if ($w.Current.ProcessId -eq $proc.Id -and $w.Current.Name -eq 'FastSend') { $win = $w; break }
}
if (-not $win) { Write-Output 'MAIN_WINDOW_NOT_FOUND'; exit 1 }

[UiClickMouse]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
# Navega para Transferências (redesign) antes de procurar o botão.
$navCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'Transferências')
$nav = $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $navCond)
if ($nav) { Click-Element $nav; Start-Sleep -Milliseconds 500 }

# Rótulo atual do botão na seção Enviar.
$btnCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'Escolher pasta')
$btn = $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $btnCond)
if (-not $btn) { Write-Output 'BUTTON_NOT_FOUND'; exit 1 }

Click-Element $btn
Start-Sleep -Seconds 2
$topWindows = Get-TopWindows $proc.Id
$titles = @($topWindows | ForEach-Object { $_.Name })
Write-Output ('WINDOWS: ' + ($titles -join ' | '))

$dialogWindow = $topWindows | Where-Object { $_.Name -eq 'Escolha a pasta para compartilhar' } | Select-Object -First 1
if (-not $dialogWindow) { Write-Output 'DIALOG_NOT_FOUND'; exit 1 }
$dialog = [System.Windows.Automation.AutomationElement]::FromHandle($dialogWindow.Handle)

$cancelCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'Cancelar')
$cancel = $dialog.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cancelCond)
if ($cancel) {
    Click-Element $cancel
    Write-Output 'CANCEL_OK'
} else {
    Write-Output 'CANCEL_NOT_FOUND'
}
