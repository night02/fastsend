Add-Type @"
using System;
using System.Runtime.InteropServices;
public class DropTest {
  [StructLayout(LayoutKind.Sequential)]
  public struct DROPFILES { public int pFiles; public int x; public int y; public int fNC; public int fWide; }
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
  [DllImport("kernel32.dll")] public static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
  [DllImport("kernel32.dll")] public static extern IntPtr GlobalLock(IntPtr h);
  [DllImport("kernel32.dll")] public static extern bool GlobalUnlock(IntPtr h);
  [DllImport("user32.dll", CharSet=CharSet.Auto)] public static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
  [DllImport("user32.dll", CharSet=CharSet.Auto)] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
  [DllImport("shell32.dll", CharSet=CharSet.Unicode)] public static extern uint DragQueryFile(IntPtr hDrop, uint index, System.Text.StringBuilder buffer, uint capacity);
  [DllImport("user32.dll", CharSet=CharSet.Auto)] public static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder buffer, int maxCount);
  [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int index);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extraInfo);
}
"@
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$rootDir = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$exe = Join-Path $rootDir 'dist\FastSend.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "Executável não encontrado: $exe" }
$payload = Join-Path $env:TEMP "fastsend-drop-payload.txt"
$destPayload = Join-Path $env:TEMP "fastsend-drop-dest"
New-Item -ItemType Directory -Force -Path $destPayload | Out-Null
Set-Content -Path $payload -Value "arrastar para teste"
$proc = Start-Process -FilePath $exe -PassThru
Start-Sleep -Seconds 4
$proc.Refresh()
for ($i = 0; $i -lt 20 -and $proc.MainWindowHandle -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 400; $proc.Refresh() }
if ($proc.MainWindowHandle -eq [IntPtr]::Zero) { throw "Janela principal não apareceu." }
$r = New-Object DropTest+RECT
[DropTest]::GetWindowRect($proc.MainWindowHandle, [ref]$r) | Out-Null
"window=$($r.Left),$($r.Top)"
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
# Redesign: ir para Transferências > Enviar para testar o campo de origem do envio.
$navCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'Transferências')
$nav = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $navCond)
if ($nav) { $nb=$nav.Current.BoundingRectangle; [DropTest]::SetCursorPos([int]($nb.Left+$nb.Width/2),[int]($nb.Top+$nb.Height/2))|Out-Null; [DropTest]::mouse_event(0x0002,0,0,0,[UIntPtr]::Zero); [DropTest]::mouse_event(0x0004,0,0,0,[UIntPtr]::Zero); Start-Sleep -Milliseconds 400 }
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
$sendCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'Enviar')
$sendBtn = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $sendCond)
if ($sendBtn) { $sb=$sendBtn.Current.BoundingRectangle; [DropTest]::SetCursorPos([int]($sb.Left+$sb.Width/2),[int]($sb.Top+$sb.Height/2))|Out-Null; [DropTest]::mouse_event(0x0002,0,0,0,[UIntPtr]::Zero); [DropTest]::mouse_event(0x0004,0,0,0,[UIntPtr]::Zero); Start-Sleep -Milliseconds 300 }
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)
$edits = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)
$target = $null
foreach ($e in $edits) {
  $b = $e.Current.BoundingRectangle
  $x = [int]($b.Left - $r.Left)
  $y = [int]($b.Top - $r.Top)
  "edit: $x,$y $([int]$b.Width)x$([int]$b.Height) hwnd=$($e.Current.NativeWindowHandle) name=$($e.Current.Name)"
  # Campo de origem (Enviar): cue/nome ou faixa do card de envio.
  if ($e.Current.Name -eq 'Arraste a pasta ou o arquivo aqui' -or ($x -gt 220 -and $x -lt 520 -and $y -gt 200 -and $y -lt 520 -and $b.Width -ge 500 -and $b.Height -le 60)) { $target = $e; break }
}
if ($null -eq $target) { throw "Campo de origem não encontrado." }
$hwnd = [IntPtr]$target.Current.NativeWindowHandle
if ($hwnd -eq [IntPtr]::Zero) { throw "HWND do campo não encontrado." }
$cls = New-Object System.Text.StringBuilder 256
[DropTest]::GetClassName($hwnd, $cls, 256) | Out-Null
"classe=$($cls.ToString()) exstyle=$([DropTest]::GetWindowLong($hwnd, -20))"

$pathBytes = [Text.Encoding]::Unicode.GetBytes($payload + "`0`0")
$dfSize = [Runtime.InteropServices.Marshal]::SizeOf([type]'DropTest+DROPFILES')
$total = $dfSize + $pathBytes.Length
$hglobal = [DropTest]::GlobalAlloc(0x0002 -bor 0x2000, [UIntPtr]::new($total))
$ptr = [DropTest]::GlobalLock($hglobal)
$df = New-Object DropTest+DROPFILES
$df.pFiles = $dfSize
$df.fWide = 1
[Runtime.InteropServices.Marshal]::StructureToPtr($df, $ptr, $false)
[Runtime.InteropServices.Marshal]::Copy($pathBytes, 0, [IntPtr]($ptr.ToInt64() + $dfSize), $pathBytes.Length)
[DropTest]::GlobalUnlock($hglobal) | Out-Null
"drop-count=$([DropTest]::DragQueryFile($hglobal, [uint32]::MaxValue, $null, 0))"
[DropTest]::PostMessage($hwnd, 0x0233, $hglobal, [IntPtr]::Zero) | Out-Null
Start-Sleep -Milliseconds 800

$value = $target.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
"campo=$value"
"esperado=$payload"
"ok=$($value -eq $payload)"

# Navega para Receber/Transferências.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$rootNav = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
$navCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'Transferências')
$nav = $rootNav.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $navCond)
if ($nav) {
  $nb = $nav.Current.BoundingRectangle
  [DropTest]::SetCursorPos([int]($nb.Left + $nb.Width/2), [int]($nb.Top + $nb.Height/2)) | Out-Null
  [DropTest]::mouse_event(0x0002,0,0,0,[UIntPtr]::Zero); [DropTest]::mouse_event(0x0004,0,0,0,[UIntPtr]::Zero)
  Start-Sleep -Milliseconds 500
  $rootNav = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
  $recvCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'Receber')
  $recv = $rootNav.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $recvCond)
  if ($recv) { $rb=$recv.Current.BoundingRectangle; [DropTest]::SetCursorPos([int]($rb.Left+$rb.Width/2),[int]($rb.Top+$rb.Height/2))|Out-Null; [DropTest]::mouse_event(0x0002,0,0,0,[UIntPtr]::Zero); [DropTest]::mouse_event(0x0004,0,0,0,[UIntPtr]::Zero); Start-Sleep -Milliseconds 500 }
}
$root2 = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
$edits2 = $root2.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)
$dest = $null
foreach ($e in $edits2) {
  $b = $e.Current.BoundingRectangle
  $x = [int]($b.Left - $r.Left)
  $y = [int]($b.Top - $r.Top)
  "edit2: $x,$y $([int]$b.Width)x$([int]$b.Height) hwnd=$($e.Current.NativeWindowHandle) name=$($e.Current.Name)"
  if ($e.Current.Name -eq 'Salvar em' -or ($b.Width -ge 600 -and $b.Width -le 640 -and $y -gt 330 -and $y -lt 410)) { $dest = $e; break }
}
if ($null -eq $dest) { throw "Campo de destino não encontrado." }
$hwnd2 = [IntPtr]$dest.Current.NativeWindowHandle
$pathBytes2 = [Text.Encoding]::Unicode.GetBytes($destPayload + "`0`0")
$hglobal2 = [DropTest]::GlobalAlloc(0x0002 -bor 0x2000, [UIntPtr]::new($dfSize + $pathBytes2.Length))
$ptr2 = [DropTest]::GlobalLock($hglobal2)
$df2 = New-Object DropTest+DROPFILES
$df2.pFiles = $dfSize
$df2.fWide = 1
[Runtime.InteropServices.Marshal]::StructureToPtr($df2, $ptr2, $false)
[Runtime.InteropServices.Marshal]::Copy($pathBytes2, 0, [IntPtr]($ptr2.ToInt64() + $dfSize), $pathBytes2.Length)
[DropTest]::GlobalUnlock($hglobal2) | Out-Null
[DropTest]::PostMessage($hwnd2, 0x0233, $hglobal2, [IntPtr]::Zero) | Out-Null
Start-Sleep -Milliseconds 800
$destValue = $dest.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
"destino=$destValue"
"destino-ok=$($destValue -eq $destPayload)"

$proc.CloseMainWindow() | Out-Null
Start-Sleep -Seconds 1
if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }
