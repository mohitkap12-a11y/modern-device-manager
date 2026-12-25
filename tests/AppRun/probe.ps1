param($Exe, $Out)
New-Item -ItemType Directory -Force $Out | Out-Null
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
  static readonly int[] S = {100,125,150,175,200,225,250,300,350,400,450,500};
  static Hdr H(int t, int size) { uint p, m; GetDisplayConfigBufferSizes(2, out p, out m); var pa = new byte[p*72]; var ma = new byte[m*64]; QueryDisplayConfig(2, ref p, pa, ref m, ma, IntPtr.Zero); var h = new Hdr(); h.type = t; h.size = size; h.a.Lo = BitConverter.ToUInt32(pa,0); h.a.Hi = BitConverter.ToInt32(pa,4); h.id = BitConverter.ToUInt32(pa,8); return h; }
  public static string Info() { var g = new Get(); g.h = H(-3, Marshal.SizeOf(typeof(Get))); int r = DisplayConfigGetDeviceInfo(ref g); int rec = -g.min; return "r=" + r + " min=" + g.min + " cur=" + g.cur + " max=" + g.max + (r==0 ? " recommended " + S[rec] + " now " + S[rec+g.cur] + " most " + S[rec+g.max] : ""); }
  public static int To(int pct) { var g = new Get(); g.h = H(-3, Marshal.SizeOf(typeof(Get))); int r = DisplayConfigGetDeviceInfo(ref g); if (r != 0) return r; var s = new Set(); s.h = H(-4, Marshal.SizeOf(typeof(Set))); s.rel = Array.IndexOf(S, pct) + g.min; return DisplayConfigSetDeviceInfo(ref s); }
}
'@
$null = [Dpi2]::SetThreadDpiAwarenessContext([IntPtr](-4))
Write-Host "modes: $((Get-CimInstance CIM_VideoControllerResolution -ErrorAction SilentlyContinue | ForEach-Object { "$($_.HorizontalResolution)x$($_.VerticalResolution)" } | Sort-Object -Unique) -join ' ')"
Get-CimInstance Win32_VideoController | ForEach-Object { Write-Host "video: $($_.Name) $($_.CurrentHorizontalResolution)x$($_.CurrentVerticalResolution)" }
Write-Host "biggest: $([Screen2]::Biggest(9000))"; Write-Host "scale: $([Dpi2]::Info())"
foreach ($w in 9000, 1680) { [Screen2]::Biggest($w); foreach ($s in 200, 175, 150) { Write-Host "$w set ${s}: $([Dpi2]::To($s)) -> $([Dpi2]::Info())" } }
$env:_CLUSTER_NETWORK_NAME_ = 'My PC'
$script:P = Start-Process $Exe -PassThru; $null = Id 'DeviceTree' 60; $null = Row 'Network adapters' 30; Start-Sleep 2
$h = [IntPtr](Wins | Select-Object -First 1).Current.NativeWindowHandle; Write-Host "window dpi $([Dpi2]::GetDpiForWindow($h))"; ShotWindow 'As it opens'
Write-Host "resize $([Dpi2]::SetWindowPos($h, [IntPtr]::Zero, 0, 0, 2360, 1600, 0x414))"; Start-Sleep 2; ShotWindow 'Bigger than the screen'
Shot 'Screen'; $P | Stop-Process; exit 0
