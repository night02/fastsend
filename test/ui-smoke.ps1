Add-Type @"
using System;
using System.Runtime.InteropServices;
public class UiSmoke {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
}
"@

$rootDir = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$exe = Join-Path $rootDir 'dist\FastSend.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "Executável não encontrado: $exe" }
$proc = Start-Process -FilePath $exe -PassThru
Start-Sleep -Seconds 5
$proc.Refresh()
for ($i = 0; $i -lt 20 -and $proc.MainWindowHandle -eq [IntPtr]::Zero; $i++) {
  Start-Sleep -Milliseconds 500
  $proc.Refresh()
}
if ($proc.MainWindowHandle -eq [IntPtr]::Zero) { throw "Janela principal não apareceu." }

[UiSmoke]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
$r = New-Object UiSmoke+RECT
[UiSmoke]::GetWindowRect($proc.MainWindowHandle, [ref]$r) | Out-Null
"window=$($r.Left),$($r.Top),$($r.Right),$($r.Bottom)"

function Click([int]$x, [int]$y) {
  [UiSmoke]::SetCursorPos($x, $y) | Out-Null
  [UiSmoke]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
  [UiSmoke]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
  Start-Sleep -Milliseconds 700
}

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
function Click-Name([string]$name) {
  $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
  $el = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
  if ($null -eq $el) { throw "Elemento não encontrado: $name" }
  $b = $el.Current.BoundingRectangle
  Click ([int]($b.Left + $b.Width / 2)) ([int]($b.Top + $b.Height / 2))
}

$sections = @('Início','Transferências','Amigos','Histórico','Configurações','Sobre')
foreach ($name in $sections) {
  Click-Name $name
  $proc.Refresh()
  if ($proc.HasExited) { throw "App fechou ao abrir $name." }
  "secao=$name viva=$(-not $proc.HasExited)"
}

# Volta para Transferências e confere o botão principal pelo nome.
Click-Name 'Transferências'
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'Criar convite e hospedar')
$button = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
if ($null -eq $button) { throw 'Botão principal não encontrado.' }
"botao-principal=OK"

# Resize para 1024x680 e repete clique nas seções.
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class UiMove {
  [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr hWnd, int x, int y, int w, int h, bool repaint);
}
"@
[UiMove]::MoveWindow($proc.MainWindowHandle, 80, 60, 1024, 680, $true) | Out-Null
Start-Sleep -Seconds 2
[UiSmoke]::GetWindowRect($proc.MainWindowHandle, [ref]$r) | Out-Null
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
foreach ($name in $sections) {
  Click-Name $name
  if ($proc.HasExited) { throw "App fechou no resize em $name." }
}
"resize=OK"

$proc.CloseMainWindow() | Out-Null
Start-Sleep -Seconds 1
if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }
"smoke=OK"
