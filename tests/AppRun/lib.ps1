# Drives the real app through Windows UI Automation, the way a screen reader does, and saves what is on the screen.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
$A = [System.Windows.Automation.AutomationElement]; $S = [System.Windows.Automation.TreeScope]
$script:Fails = 0; $script:N = 0
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Screen2 {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct DEVMODE { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; public ushort a, b, size, extra; public uint fields; public int x, y; public uint o, f; public short c, d, y2, t, col; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public ushort logpix; public uint bpp, w, h, flags, freq, i1, i2, i3, i4, i5, i6, i7, i8; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string n, int m, ref DEVMODE d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsW(ref DEVMODE d, int f);
    public static string Biggest(int maxW) { var d = new DEVMODE(); d.size = (ushort)Marshal.SizeOf(typeof(DEVMODE)); var best = d; for (int i = 0; EnumDisplaySettingsW(null, i, ref d); i++) if (d.w <= maxW && d.w * d.h > best.w * best.h) best = d; return best.w == 0 ? "no modes" : best.w + "x" + best.h + " -> " + ChangeDisplaySettingsW(ref best, 0); }
}
'@
Write-Host "screen: $([Screen2]::Biggest(1680))"; (New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 1
function Shot($name) { Start-Sleep -Milliseconds 700; $script:N++; $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds; $i = New-Object System.Drawing.Bitmap $b.Width, $b.Height; $g = [System.Drawing.Graphics]::FromImage($i); $g.CopyFromScreen(0, 0, 0, 0, $i.Size); $f = Join-Path $Out ('{0:d2} {1}.png' -f $script:N, $name); $i.Save($f); $g.Dispose(); $i.Dispose(); Write-Host "SHOT $name" }
function Check($name, [bool]$ok) { if ($ok) { Write-Host "PASS $name" } else { Write-Host "FAIL $name"; $script:Fails++ } }
# Every window of the app. One that belongs to another window sits under it.
function Wins { $c = New-Object System.Windows.Automation.PropertyCondition $A::ProcessIdProperty, $script:P.Id; $k = New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, ([System.Windows.Automation.ControlType]::Window)
    $l = @($A::RootElement.FindAll($S::Children, $c)); $all = $l; for ($d = 0; $d -lt 3 -and $l; $d++) { $l = @($l | ForEach-Object { $_.FindAll($S::Children, $k) }); $all += $l }; [array]::Reverse($all); $all | Where-Object { $_ } }
function CloseWin($w) { if ($x = Pattern $w ([System.Windows.Automation.WindowPattern]::Pattern)) { $x.Close(); Start-Sleep 2 } }
function Find($prop, $value, $type = $null, $secs = 10) {
    $c = New-Object System.Windows.Automation.PropertyCondition $prop, $value
    if ($type) { $c = New-Object System.Windows.Automation.AndCondition $c, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $type) }
    $until = (Get-Date).AddSeconds($secs)
    do { foreach ($w in Wins) { $e = $w.FindFirst($S::Subtree, $c); if ($e) { return $e } }; Start-Sleep -Milliseconds 250 } while ((Get-Date) -lt $until)
    Write-Host "  not found: $value"; return $null
}
function Id($id, $secs = 10) { Find $A::AutomationIdProperty $id $null $secs }
function Named($name, $type = $null, $secs = 10) { Find $A::NameProperty $name $type $secs }
function Pattern($e, $p) { if (-not $e) { return $null }; $o = $null; if ($e.TryGetCurrentPattern($p, [ref]$o)) { $o } }
function Press($e) { if ($x = Pattern $e ([System.Windows.Automation.InvokePattern]::Pattern)) { $x.Invoke() } elseif ($x = Pattern $e ([System.Windows.Automation.TogglePattern]::Pattern)) { $x.Toggle() } elseif ($x = Pattern $e ([System.Windows.Automation.ExpandCollapsePattern]::Pattern)) { $x.Expand() } elseif ($x = Pattern $e ([System.Windows.Automation.SelectionItemPattern]::Pattern)) { $x.Select() } else { Write-Host '  cannot press'; return }; Start-Sleep -Milliseconds 500 }
function Open($e) { if ($x = Pattern $e ([System.Windows.Automation.ExpandCollapsePattern]::Pattern)) { $x.Expand(); Start-Sleep -Milliseconds 400 } }
function Pick($e) { if ($x = Pattern $e ([System.Windows.Automation.ScrollItemPattern]::Pattern)) { $x.ScrollIntoView() }; if ($x = Pattern $e ([System.Windows.Automation.SelectionItemPattern]::Pattern)) { $x.Select() } else { Write-Host '  cannot select' }; Start-Sleep -Milliseconds 600 }
function Row($name, $secs = 10) { Named $name ([System.Windows.Automation.ControlType]::TreeItem) $secs }
function TextOf($e) { if (-not $e) { return '' }; ($e.FindAll($S::Subtree, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name } | Where-Object { $_ }) -join ' | ' }
function Keys($k) { [System.Windows.Forms.SendKeys]::SendWait($k); Start-Sleep -Milliseconds 500 }
