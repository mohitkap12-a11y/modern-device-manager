using System.Runtime.InteropServices;

namespace ModernDeviceManager.UI;

/// <summary>Hears from Windows when devices come, go or change. A burst arrives for one plug-in, so the caller waits a moment before it reads.</summary>
static unsafe class HardwareWatch
{
    const uint DeviceChange = 0x219; const nint NodesChanged = 7;
    static nint _window; static Action? _changed;

    public static void Start(nint window, Action changed) { _window = window; _changed = changed; SetWindowSubclass(window, &OnMessage, 1, 0); }
    public static void Stop() { _changed = null; if (_window != 0) RemoveWindowSubclass(_window, &OnMessage, 1); _window = 0; }

    [UnmanagedCallersOnly]
    static nint OnMessage(nint h, uint msg, nint w, nint l, nuint id, nuint data)
    {
        if (msg == DeviceChange && w == NodesChanged) _changed?.Invoke();
        return DefSubclassProc(h, msg, w, l);
    }

    [DllImport("comctl32.dll")] static extern bool SetWindowSubclass(nint h, delegate* unmanaged<nint, uint, nint, nint, nuint, nuint, nint> fn, nuint id, nuint data);
    [DllImport("comctl32.dll")] static extern bool RemoveWindowSubclass(nint h, delegate* unmanaged<nint, uint, nint, nint, nuint, nuint, nint> fn, nuint id);
    [DllImport("comctl32.dll")] static extern nint DefSubclassProc(nint h, uint msg, nint w, nint l);
}
