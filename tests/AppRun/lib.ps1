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
function Shot($name) { if ($env:APP_SHOT -eq 'window') { ShotWindow $name; return }; Start-Sleep -Milliseconds 700; $script:N++; $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds; $i = New-Object System.Drawing.Bitmap $b.Width, $b.Height; $g = [System.Drawing.Graphics]::FromImage($i); $g.CopyFromScreen(0, 0, 0, 0, $i.Size); $f = Join-Path $Out ('{0:d2} {1}.png' -f $script:N, $name); $i.Save($f); $g.Dispose(); $i.Dispose(); Write-Host "SHOT $name" }
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Print2 { [StructLayout(LayoutKind.Sequential)] public struct R { public int l, t, r, b; } [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f); [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r); }
'@
# The app's window alone, also when Windows' first-run page covers the screen.
function ShotWindow($name) { Start-Sleep 1; $h = [IntPtr](Wins | Select-Object -First 1).Current.NativeWindowHandle; if ($h -eq [IntPtr]::Zero) { return }; $r = New-Object Print2+R; $null = [Print2]::GetWindowRect($h, [ref]$r); $i = New-Object System.Drawing.Bitmap ($r.r - $r.l), ($r.b - $r.t); $g = [System.Drawing.Graphics]::FromImage($i); $dc = $g.GetHdc(); $ok = [Print2]::PrintWindow($h, $dc, 2); $g.ReleaseHdc($dc); $script:N++; $i.Save((Join-Path $Out ('{0:d2} {1}.png' -f $script:N, $name))); Write-Host "SHOT window $name $ok" }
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
function Pick($e) { if (-not $e) { Write-Host '  cannot select'; return }; if ($x = Pattern $e ([System.Windows.Automation.ScrollItemPattern]::Pattern)) { $x.ScrollIntoView() }; if ($x = Pattern $e ([System.Windows.Automation.SelectionItemPattern]::Pattern)) { $x.Select() } else { Write-Host '  cannot select' }; Start-Sleep -Milliseconds 600 }
function Row($name, $secs = 10) { Named $name ([System.Windows.Automation.ControlType]::TreeItem) $secs }
function TextOf($e) { if (-not $e) { return '' }; ($e.FindAll($S::Subtree, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name } | Where-Object { $_ }) -join ' | ' }
function Keys($k) { [System.Windows.Forms.SendKeys]::SendWait($k); Start-Sleep -Milliseconds 500 }
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Tell { [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, string l, uint f, uint t, out IntPtr r); public static void Theme() { IntPtr r; SendMessageTimeoutW((IntPtr)0xffff, 0x1A, IntPtr.Zero, "ImmersiveColorSet", 2, 3000, out r); } }
'@
# Changes the Windows setting the way Settings does: the registry, then a word to every open window.
function Theme($light) { $k = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'; foreach ($v in 'AppsUseLightTheme', 'SystemUsesLightTheme') { Set-ItemProperty $k $v ([int]$light) -Type DWord }; [Tell]::Theme(); Start-Sleep 3 }
# How bright a window is on the screen, from 0 to 255: all of it, and its title bar next to the caption buttons.
function Bright($w) { $r = $w.Current.BoundingRectangle; $i = New-Object System.Drawing.Bitmap ([int]$r.Width), ([int]$r.Height); $g = [System.Drawing.Graphics]::FromImage($i); $g.CopyFromScreen([int]$r.X, [int]$r.Y, 0, 0, $i.Size)
    $at = { param($x, $y) $i.GetPixel([int]$x, [int]$y).GetBrightness() * 255 }; $body = 0; $n2 = 0; for ($x = 20; $x -lt $r.Width - 20; $x += 23) { for ($y = 60; $y -lt $r.Height - 10; $y += 19) { $body += & $at $x $y; $n2++ } }
    [pscustomobject]@{ Body = [int]($body / $n2); Bar = [int](& $at ($r.Width - 160) 8) } }
