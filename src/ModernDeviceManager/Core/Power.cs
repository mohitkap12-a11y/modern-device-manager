using System.Management;
namespace ModernDeviceManager.Core;

/// <summary>The three Power Management settings, from the WMI classes the kernel exposes for each device.</summary>
public sealed class PowerSettings
{
    public bool? AllowOff, Wake, MagicOnly;
    public bool Any => AllowOff != null || Wake != null || MagicOnly != null;

    static ManagementObject? Find(string cls, string id)
    {
        try
        {
            using var s = new ManagementObjectSearcher(new ManagementScope(@"\\.\root\wmi"), new ObjectQuery("SELECT * FROM " + cls));
            foreach (var o in s.Get().Cast<ManagementObject>())
            {
                // InstanceName is the device instance id followed by _0.
                var n = o["InstanceName"] as string ?? ""; var i = n.LastIndexOf('_');
                if (i > 0 && n.AsSpan(0, i).Equals(id, StringComparison.OrdinalIgnoreCase)) return o;
                o.Dispose();
            }
        }
        catch (Exception e) when (e is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { }
        return null;
    }
    static bool? Get(string cls, string prop, string id) { using var o = Find(cls, id); return o?[prop] as bool?; }
    static void Set(string cls, string prop, string id, bool v)
    {
        using var o = Find(cls, id) ?? throw new DeviceException("The device no longer offers this power setting.", 0);
        o[prop] = v; o.Put();
    }

    public static PowerSettings Read(string id) => new() { AllowOff = Get("MSPower_DeviceEnable", "Enable", id), Wake = Get("MSPower_DeviceWakeEnable", "Enable", id), MagicOnly = Get("MSNdis_DeviceWakeOnMagicPacketOnly", "EnableWakeOnMagicPacketOnly", id) };
    public static void Write(string id, PowerSettings was, PowerSettings now)
    {
        if (now.AllowOff is { } a && a != was.AllowOff) Set("MSPower_DeviceEnable", "Enable", id, a);
        if (now.Wake is { } w && w != was.Wake) Set("MSPower_DeviceWakeEnable", "Enable", id, w);
        if (now.MagicOnly is { } m && m != was.MagicOnly) Set("MSNdis_DeviceWakeOnMagicPacketOnly", "EnableWakeOnMagicPacketOnly", id, m);
    }
}
