using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media.Imaging;
using ModernDeviceManager.Core;

namespace ModernDeviceManager.UI;

/// <summary>Icons come from Windows while the app runs. None are shipped with it.</summary>
static unsafe class Icons
{
    sealed record Pixels(int W, int H, byte[] Bgra);
    static readonly Dictionary<Guid, Pixels?> Raw = []; static readonly Dictionary<Guid, WriteableBitmap?> Ready = [];

    /// <summary>Reads class icons off the UI thread.</summary>
    public static void Load(IEnumerable<Guid> classes)
    {
        foreach (var c in classes.Distinct()) lock (Raw) { if (!Raw.ContainsKey(c)) Raw[c] = Native.SetupDiLoadClassIcon(c, out var h, out _) ? Take(h) : null; }
    }
    /// <summary>UI thread only.</summary>
    public static WriteableBitmap? Class(Guid c)
    {
        if (Ready.TryGetValue(c, out var b)) return b;
        Load(new[] { c }); Pixels? p; lock (Raw) p = Raw[c];
        return Ready[c] = p == null ? (c == Devices.UnknownClass ? null : Class(Devices.UnknownClass)) : Make(p);
    }
    public static WriteableBitmap? ForDevice(Device d)
    {
        try { using var s = new DevSet(d.Id); if (Native.SetupDiLoadDeviceIcon(s.Set, ref s.Data, 48, 48, 0, out var h) && Take(h) is { } p) return Make(p); } catch (DeviceException) { }
        return Class(d.ClassGuid);
    }
    static WriteableBitmap Make(Pixels p) { var b = new WriteableBitmap(p.W, p.H); using (var s = b.PixelBuffer.AsStream()) s.Write(p.Bgra); b.Invalidate(); return b; }

    [StructLayout(LayoutKind.Sequential)] struct ICONINFO { public int Icon; public uint X, Y; public nint Mask, Color; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, Stride; public ushort Planes, Bpp; public nint Bits; }
    [StructLayout(LayoutKind.Sequential)] struct BMI { public uint Size; public int W, H; public ushort Planes, Bpp; public uint Comp, Img; public int Xp, Yp; public uint Used, Imp; public fixed uint Colors[4]; }
    [DllImport("user32.dll")] static extern bool GetIconInfo(nint h, out ICONINFO i);
    [DllImport("gdi32.dll")] static extern int GetObjectW(nint h, int n, out BITMAP b);
    [DllImport("gdi32.dll")] static extern int GetDIBits(nint dc, nint bmp, uint start, uint lines, byte* bits, ref BMI bi, uint usage);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint h);
    [DllImport("user32.dll")] static extern nint GetDC(nint h);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint h, nint dc);

    /// <summary>Copies an icon's pixels and destroys it.</summary>
    static Pixels? Take(nint icon)
    {
        if (icon == 0 || !GetIconInfo(icon, out var ii)) return null;
        var dc = GetDC(0);
        try
        {
            if (ii.Color == 0 || GetObjectW(ii.Color, sizeof(BITMAP), out var bm) == 0) return null;
            byte[] Bits(nint bmp)
            {
                var b = new byte[bm.W * bm.H * 4]; var bi = new BMI { Size = 40, W = bm.W, H = -bm.H, Planes = 1, Bpp = 32 };
                fixed (byte* p = b) GetDIBits(dc, bmp, 0, (uint)bm.H, p, ref bi, 0); return b;
            }
            var px = Bits(ii.Color); var alpha = false; for (var i = 3; i < px.Length && !alpha; i += 4) alpha = px[i] != 0;
            var mask = alpha ? null : Bits(ii.Mask); // old icons have no alpha channel, only a mask
            for (var i = 0; i < px.Length; i += 4)
            {
                if (mask != null) px[i + 3] = mask[i] == 0 ? (byte)255 : (byte)0;
                var a = px[i + 3]; px[i] = (byte)(px[i] * a / 255); px[i + 1] = (byte)(px[i + 1] * a / 255); px[i + 2] = (byte)(px[i + 2] * a / 255);
            }
            return new(bm.W, bm.H, px);
        }
        finally { ReleaseDC(0, dc); if (ii.Color != 0) DeleteObject(ii.Color); if (ii.Mask != 0) DeleteObject(ii.Mask); Native.DestroyIcon(icon); }
    }
}
