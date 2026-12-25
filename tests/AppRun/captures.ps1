# High-resolution pictures of the real app for a video. For throwaway machines only.
param($Exe, $Out)
trap { Write-Host "ERROR $_ $($_.InvocationInfo.PositionMessage)"; exit 1 }
New-Item -ItemType Directory -Force $Out | Out-Null; $Out = (Resolve-Path $Out).Path
. "$PSScriptRoot/lib.ps1"
Add-Type @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class Dpi2 {
  [StructLayout(LayoutKind.Sequential)] struct LUID { public uint Lo; public int Hi; }
  [StructLayout(LayoutKind.Sequential)] struct Hdr { public int type; public int size; public LUID a; public uint id; }
  [StructLayout(LayoutKind.Sequential)] struct Get { public Hdr h; public int min, cur, max; }
  [StructLayout(LayoutKind.Sequential)] struct Set { public Hdr h; public int rel; }
  [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint f, out uint p, out uint m);
  [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint f, ref uint p, byte[] pa, ref uint m, byte[] ma, IntPtr z);
  [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref Get g);
  [DllImport("user32.dll")] static extern int DisplayConfigSetDeviceInfo(ref Set g);
  [DllImport("user32.dll")] public static extern uint GetDpiForSystem();
  [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f);
  [StructLayout(LayoutKind.Sequential)] public struct R { public int l, t, r, b; }
  [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out R r, int n);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  static readonly int[] S = {100,125,150,175,200,225,250,300,350,400,450,500};
  static Hdr H(int t, int size) { uint p, m; GetDisplayConfigBufferSizes(2, out p, out m); var pa = new byte[p*72]; var ma = new byte[m*64]; QueryDisplayConfig(2, ref p, pa, ref m, ma, IntPtr.Zero); var h = new Hdr(); h.type = t; h.size = size; h.a.Lo = BitConverter.ToUInt32(pa,0); h.a.Hi = BitConverter.ToInt32(pa,4); h.id = BitConverter.ToUInt32(pa,8); return h; }
  public static string Info() { var g = new Get(); g.h = H(-3, Marshal.SizeOf(typeof(Get))); int r = DisplayConfigGetDeviceInfo(ref g); int rec = -g.min; return "r=" + r + " min=" + g.min + " cur=" + g.cur + " max=" + g.max + (r==0 ? " recommended " + S[rec] + " now " + S[rec+g.cur] + " most " + S[rec+g.max] : ""); }
  public static int To(int pct) { var g = new Get(); g.h = H(-3, Marshal.SizeOf(typeof(Get))); int r = DisplayConfigGetDeviceInfo(ref g); if (r != 0) return r; var s = new Set(); s.h = H(-4, Marshal.SizeOf(typeof(Set))); s.rel = Array.IndexOf(S, pct) + g.min; return DisplayConfigSetDeviceInfo(ref s); }
}
'@
$refs = @((Get-ChildItem "$PSHOME/ref/*.dll").FullName) + @([AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.Location -and $_.GetName().Name -match '^System\.Drawing\.Common$|^System\.Private\.Windows' } | ForEach-Object Location)
Add-Type -ReferencedAssemblies $refs @'
using System; using System.Collections.Generic; using System.Drawing; using System.Diagnostics; using System.Runtime.InteropServices; using System.Threading;
public static class Rec2 {
  [StructLayout(LayoutKind.Sequential)] public struct R { public int l, t, r, b; }
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out R r, int n);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
  public static List<Bitmap> F = new List<Bitmap>(); public static List<long> T = new List<long>(); static volatile bool on; static Thread th;
  // One picture of the window, without the invisible border around it.
  public static Bitmap One(IntPtr h) { SetThreadDpiAwarenessContext((IntPtr)(-4)); R w, v; GetWindowRect(h, out w); DwmGetWindowAttribute(h, 9, out v, 16); var b = new Bitmap(w.r - w.l, w.b - w.t); using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); }
    var c = new Rectangle(v.l - w.l, v.t - w.t, v.r - v.l, v.b - v.t); if (c.Size == b.Size) return b; var o = b.Clone(c, b.PixelFormat); b.Dispose(); return o; }
  public static void Start(IntPtr h, int max) { F.Clear(); T.Clear(); on = true; var s = Stopwatch.StartNew(); th = new Thread(() => { while (on && F.Count < max) { T.Add(s.ElapsedMilliseconds); F.Add(One(h)); } }); th.Start(); }
  public static int Stop(string dir) { on = false; th.Join(); System.IO.Directory.CreateDirectory(dir); for (int i = 0; i < F.Count; i++) { F[i].Save(System.IO.Path.Combine(dir, i.ToString("d3") + ".jpg"), System.Drawing.Imaging.ImageFormat.Jpeg); F[i].Dispose(); } System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "times.txt"), T.ConvertAll(x => x.ToString())); return F.Count; }
}
'@

$CT = [System.Windows.Automation.ControlType]; $null = [Dpi2]::SetThreadDpiAwarenessContext([IntPtr](-4))
Write-Host "$((Get-CimInstance Win32_OperatingSystem).Caption) $([Environment]::OSVersion.Version)"; Write-Host "scale to 200: $([Dpi2]::To(200)) $([Dpi2]::Info())"
function Hw($win) { [IntPtr]$win.Current.NativeWindowHandle }
function Main { Wins | Where-Object { $_.Current.Name -eq 'Modern Device Manager' } | Select-Object -First 1 }
function Snap($win, $name) { Start-Sleep -Milliseconds 900; $b = [Rec2]::One((Hw $win)); $b.Save("$Out/$name.png"); Write-Host "SNAP $name $($b.Width)x$($b.Height) dpi $([Dpi2]::GetDpiForWindow((Hw $win)))"; $b.Dispose() }
function Big($win, $wide, $high) { $null = [Dpi2]::SetWindowPos((Hw $win), [IntPtr]::Zero, 0, 0, $wide, $high, 0x414); Start-Sleep 2 }
function Tab($n) { Pick (Named $n $CT::ListItem 4); Start-Sleep 3 }
function View($n) { Press (Id 'ViewButton'); Press (Id "View$n"); Start-Sleep 6 }
function Edit($id) { (Id $id).FindFirst($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::Edit)) }
function SetText2($text) { $e = Named 'Find a driver'; $x = Pattern $e ([System.Windows.Automation.ValuePattern]::Pattern); if (-not $x) { $x = Pattern ($e.FindFirst($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::Edit))) ([System.Windows.Automation.ValuePattern]::Pattern) }; $x.SetValue($text) }
function SetText($id, $text) { (Pattern (Edit $id) ([System.Windows.Automation.ValuePattern]::Pattern)).SetValue($text) }
$env:_CLUSTER_NETWORK_NAME_ = 'My PC'

$script:P = Start-Process $Exe -PassThru; $null = Id 'DeviceTree' 60; $null = Row 'Network adapters' 40; Start-Sleep 3
# a disabled device: Microsoft's test network card, added for this
Press (Id 'MoreButton'); Press (Id 'LegacyButton'); Start-Sleep 2; Press (Id 'LegacyList'); Start-Sleep 1; Pick (Named 'Network adapters' $CT::ListItem 4); Press (Id 'StepNext'); for ($k = 0; $k -lt 60 -and -not (Id 'DriverList' 1).FindFirst($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::ListItem)); $k++) { Start-Sleep 1 }
        SetText2 'KM-TEST'; Start-Sleep 1; Pick ((Id 'DriverList').FindFirst($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::ListItem))); Press (Id 'StepNext'); Start-Sleep 1; Press (Id 'PrimaryButton' 6); $null = Named 'The hardware was installed' $null 90; Press (Named 'Close' $CT::Button); Start-Sleep 3
for ($k = 0; $k -lt 10; $k++) { Open (Row 'Network adapters'); Pick ((Id 'DeviceTree').FindAll($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::TreeItem)) | Where-Object { $_.Current.Name -like '*KM-TEST*' } | Select-Object -First 1); Start-Sleep 2; if (Id 'ToggleButton' 1) { break } }
Press (Id 'ToggleButton'); Start-Sleep 2; Press (Id 'PrimaryButton' 6); Start-Sleep 6; Write-Host "test card: $((Get-PnpDevice -FriendlyName '*KM-TEST*').Problem)"; $P | Stop-Process; Start-Sleep 1

foreach ($mode in 'light', 'dark') {
    Theme ($mode -eq 'light'); $script:P = Start-Process $Exe -PassThru; $null = Id 'DeviceTree' 60; $null = Row 'Network adapters' 40; Start-Sleep 3; $main = Main; Big $main 2376 1608
    Snap $main "$mode 01 Start page"
    Open (Row 'Network adapters'); Open (Row 'Disk drives'); $dev = (Id 'DeviceTree').FindAll($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::TreeItem)) | Where-Object { $_.Current.Name -like '*Hyper-V Network Adapter*' } | Select-Object -First 1
    Pick $dev; Start-Sleep 1; Snap $main "$mode 02 General"; Tab 'Driver'; Snap $main "$mode 03 Driver"; Tab 'Details'; Snap $main "$mode 04 Details"; Tab 'Events'; Snap $main "$mode 05 Events"; Tab 'General'
    # driver picker and properties window
    Press (Id 'UpdateButton'); Start-Sleep 2; $up = Wins | Where-Object { $_.Current.Name -like 'Update driver*' } | Select-Object -First 1; Big $up 1336 1208; Snap $up "$mode 06 Update driver"; Press (Id 'UpdateBrowse'); Press (Id 'UpdatePick'); Start-Sleep 5; Press (Id 'CompatibleBox'); Start-Sleep 12; Snap $up "$mode 07 Driver picker"; CloseWin $up
    Press (Id 'MoreButton'); Press (Id 'PropertiesButton'); Start-Sleep 3; $pw = Wins | Where-Object { $_.Current.Name -like '*properties' } | Select-Object -First 1; Big $pw 1296 1448; Snap $pw "$mode 08 Properties window"; CloseWin $pw
    foreach ($q in 'virtual') { SetText 'SearchBox' $q; Start-Sleep 2; Snap $main "$mode 09 Search"; SetText 'SearchBox' ''; Start-Sleep 2 }
    View 'DevicesByConnection'; Snap $main "$mode 10 Devices by connection"; View 'DevicesByDriver'; Snap $main "$mode 11 Devices by driver"; View 'DevicesByType'
    Open (Row 'Network adapters'); $km = (Id 'DeviceTree').FindAll($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::TreeItem)) | Where-Object { $_.Current.Name -like '*KM-TEST*' } | Select-Object -First 1; Pick $km; Start-Sleep 1
    Snap $main "$mode 13 Disabled device"; Press (Id 'ToggleButton'); Start-Sleep 6; Press (Id 'ToggleButton'); Start-Sleep 2; Snap $main "$mode 12 Disable question"; Press (Id 'PrimaryButton' 6); Start-Sleep 6
    $dev = (Id 'DeviceTree').FindAll($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::TreeItem)) | Where-Object { $_.Current.Name -like '*Hyper-V Network Adapter*' } | Select-Object -First 1; Pick $dev; Start-Sleep 1
    # recordings
    [Rec2]::Start((Hw $main), 60); Start-Sleep -Milliseconds 400; $text = ''; foreach ($c in 'network'.ToCharArray()) { $text += $c; SetText 'SearchBox' $text; Start-Sleep -Milliseconds 260 }; Start-Sleep 1; Write-Host "REC search $([Rec2]::Stop("$Out/rec $mode search"))"; SetText 'SearchBox' ''; Start-Sleep 2
    if ($true) { $to = [int]($mode -eq 'dark'); [Rec2]::Start((Hw $main), 60); Start-Sleep -Milliseconds 500; $k2 = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'; Set-ItemProperty $k2 AppsUseLightTheme $to; Set-ItemProperty $k2 SystemUsesLightTheme $to; [Tell]::Theme(); Start-Sleep 2; Write-Host "REC theme $([Rec2]::Stop("$Out/rec $mode theme switch"))" }
    $P | Stop-Process; Start-Sleep 1
}
exit 0
