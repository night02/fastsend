Add-Type @"
using System;
using System.Runtime.InteropServices;
public class UICheck {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
}
"@
$rootDir = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$exe = Join-Path $rootDir 'dist\FastSend.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "Executável não encontrado: $exe" }
$proc = Start-Process -FilePath $exe -PassThru
Start-Sleep -Seconds 4
$proc.Refresh()
for ($i = 0; $i -lt 20 -and $proc.MainWindowHandle -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 400; $proc.Refresh() }
if ($proc.MainWindowHandle -eq [IntPtr]::Zero) { throw "Janela principal não apareceu." }
[UICheck]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
$r = New-Object UICheck+RECT
[UICheck]::GetWindowRect($proc.MainWindowHandle, [ref]$r) | Out-Null
[UICheck]::SetCursorPos($r.Left + 112, $r.Top + 258) | Out-Null
[UICheck]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
[UICheck]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
Start-Sleep -Seconds 1
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
$all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
$names = @()
foreach ($e in $all) { if ($e.Current.Name) { $names += $e.Current.Name } }
foreach ($needle in @('PEDIDO POR NICK', 'Adicionar', 'PESSOAS POR PERTO · MESMA REDE', 'Reenviar pedido')) {
  if ($names -contains $needle) { "ok=$needle" } else { "missing=$needle" }
}
[UICheck]::SetCursorPos($r.Left + 112, $r.Top + 438) | Out-Null
[UICheck]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
[UICheck]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
Start-Sleep -Seconds 1
$all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
$names = @()
foreach ($e in $all) { if ($e.Current.Name) { $names += $e.Current.Name } }
foreach ($needle in @('NOTAS DA RELEASE', 'ÚLTIMAS TRANSFERÊNCIAS', 'SOMENTE NESTE PC', 'Copiar diagnóstico')) {
  if ($names -contains $needle) { "ok=$needle" } else { "missing=$needle" }
}
$proc.CloseMainWindow() | Out-Null
Start-Sleep -Seconds 1
if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }
