Add-Type @"
using System;
using System.Runtime.InteropServices;
public class UIDump {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
}
"@
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$rootDir = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$exe = Join-Path $rootDir 'dist\FastSend.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "Executável não encontrado: $exe" }
$proc = Start-Process -FilePath $exe -PassThru
Start-Sleep -Seconds 4
$proc.Refresh()
for ($i = 0; $i -lt 20 -and $proc.MainWindowHandle -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 400; $proc.Refresh() }
if ($proc.MainWindowHandle -eq [IntPtr]::Zero) { throw "Janela principal não apareceu." }
[UIDump]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
$r = New-Object UIDump+RECT
[UIDump]::GetWindowRect($proc.MainWindowHandle, [ref]$r) | Out-Null
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)

function Click([int]$x, [int]$y) {
  [UIDump]::SetCursorPos($x, $y) | Out-Null
  [UIDump]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
  [UIDump]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
  Start-Sleep -Milliseconds 600
}

$sections = @('Início','Transferências','Amigos','Histórico','Configurações','Sobre')

foreach ($name in $sections) {
  $condName = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
  $el = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condName)
  if ($el) {
    $b = $el.Current.BoundingRectangle
    Click ([int]($b.Left + $b.Width/2)) ([int]($b.Top + $b.Height/2))
  }
  "=== $name ==="
  $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
  foreach ($e in $all) {
    $n = $e.Current.Name
    if (-not $n) { continue }
    if ($n.Length -gt 70) { $n = $n.Substring(0, 70) + '...' }
    $b = $e.Current.BoundingRectangle
    $x = [int]($b.Left - $r.Left)
    $y = [int]($b.Top - $r.Top)
    $w = [int]$b.Width
    $h = [int]$b.Height
    if ($w -lt 20 -or $h -lt 8) { continue }
    if ($x -lt 224) { continue }
    "{0,4},{1,4} {2,4}x{3,-4} [{4}] {5}" -f $x,$y,$w,$h,$e.Current.ControlType.ProgrammaticName.Substring(13),$n
  }
}
$proc.CloseMainWindow() | Out-Null
Start-Sleep -Seconds 1
if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }
