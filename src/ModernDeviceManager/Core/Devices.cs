using System.Security.Principal;
using static ModernDeviceManager.Core.Native;
namespace ModernDeviceManager.Core;

public sealed class Device
{
    public required uint DevInst; public required string Id; public required string Name; public required Guid ClassGuid; public required string ClassName;
    public bool Present, Hidden, ClassHidden; public uint Status, Problem; public string? ParentId, Inf; public Guid Container;
    public bool Disabled => Problem is 22 or 29;
    public bool HasProblem => Problem != 0 && Problem != 45 && !Disabled;
    /// <summary>What "Show hidden devices" adds: devices that are not connected and ones that ask not to be listed.</summary>
    public bool IsHidden => !Present || Hidden || ClassHidden;
    /// <summary>Windows marks devices the computer can't run without as not disableable.</summary>
    public bool CanDisable => Present && !Disabled && (Status & DN_DISABLEABLE) != 0;
}

public static unsafe class Devices
{
    public static readonly Guid UnknownClass = new("4d36e97e-e325-11ce-bfc1-08002be10318"), ComputerClass = new("4d36e966-e325-11ce-bfc1-08002be10318");
    /// <summary>As Settings shows it, such as "Windows 11 Pro, version 25H2 (build 26200.1)".</summary>
    public static string WindowsName
    {
        get
        {
            using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"); var v = Environment.OSVersion.Version; string Get(string n) => k?.GetValue(n)?.ToString() ?? "";
            var name = Get("ProductName") is { Length: > 0 } p ? p : "Windows"; if (v.Build >= 22000) name = name.Replace("Windows 10", "Windows 11"); // Windows 11 still calls itself 10 there
            return $"{name}{(Get("DisplayVersion") is { Length: > 0 } d ? $", version {d}" : "")} (build {v.Build}.{Get("UBR")})";
        }
    }
    public static bool IsAdmin { get; } = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    public static string IdOf(uint devInst)
    {
        if (CM_Get_Device_ID_Size(out var n, devInst, 0) != CR_SUCCESS) return "";
        var b = new char[n + 1]; fixed (char* p = b) return CM_Get_Device_IDW(devInst, p, n + 1, 0) == CR_SUCCESS ? new string(b, 0, (int)n) : "";
    }

    public static List<Device> List()
    {
        var list = new List<Device>(); var classes = new Dictionary<Guid, (string Name, bool Hidden)>();
        var set = SetupDiGetClassDevsW(null, null, 0, DIGCF_ALLCLASSES);
        if (set == INVALID) throw WinError.Last("SetupDiGetClassDevs");
        try
        {
            var d = NewDevInfo();
            for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref d); i++) if (Read(d.DevInst, d.ClassGuid, classes) is { } dev) list.Add(dev);
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        // The invisible root of the tree is not a device.
        list.RemoveAll(x => x.Id.StartsWith(@"HTREE\", StringComparison.OrdinalIgnoreCase));
        return list;
    }

    public static Device? Find(string id)
    {
        if (CM_Locate_DevNodeW(out var di, id, 1) != CR_SUCCESS) return null;
        return Read(di, Props.Get(di, Keys.ClassGuid)?.Guid ?? Guid.Empty, []);
    }

    static Device? Read(uint di, Guid cls, Dictionary<Guid, (string Name, bool Hidden)> classes)
    {
        var id = IdOf(di); if (id.Length == 0) return null;
        if (!classes.TryGetValue(cls, out var c)) classes[cls] = c = (ClassName(cls), cls != Guid.Empty && Props.GetClass(cls, Keys.ClassNoDisplay)?.Bool == true);
        var present = CM_Get_DevNode_Status(out var status, out var problem, di, 0) == CR_SUCCESS;
        if (!present) { status = 0; problem = 45; }
        else if ((status & DN_HAS_PROBLEM) == 0) problem = 0;
        return new Device
        {
            DevInst = di, Id = id, ClassGuid = cls, ClassName = c.Name, ClassHidden = c.Hidden, Present = present, Status = status, Problem = problem, Hidden = (status & DN_NO_SHOW_IN_DM) != 0,
            Name = Props.Str(di, Keys.FriendlyName) ?? Props.Str(di, Keys.DeviceDesc) ?? "Unknown device",
            ParentId = Props.Get(di, Keys.Parent)?.Str, Container = Props.Get(di, Keys.ContainerId)?.Guid ?? Guid.Empty, Inf = Props.Get(di, Keys.DriverInf)?.Str
        };
    }

    public static string ClassName(Guid cls) => cls == Guid.Empty || cls == UnknownClass ? "Other devices" : Props.GetClass(cls, Keys.ClassName)?.Str is { Length: > 0 } s ? Props.Resolve(s) : SetupName(cls) ?? Props.GetClass(cls, Keys.ClassId)?.Str ?? "Other devices";
    static string? SetupName(Guid cls) { var b = stackalloc char[256]; return SetupDiGetClassDescriptionW(cls, b, 256, out _) && *b != 0 ? new string(b) : null; }

    public static List<(Guid Id, string Name)> Classes()
    {
        var l = new List<(Guid, string)>();
        for (uint i = 0; ; i++)
        {
            var cr = CM_Enumerate_Classes(i, out var g, 0); if (cr == CR_NO_SUCH_VALUE) break; if (cr != CR_SUCCESS) { if (i > 5000) break; continue; }
            if (Props.GetClass(g, Keys.ClassNoDisplay)?.Bool == true) continue;
            if (Props.GetClass(g, Keys.ClassName)?.Str is { Length: > 0 } n) l.Add((g, Props.Resolve(n)));
        }
        return [.. l.OrderBy(x => x.Item2, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>Asks Plug and Play to look for new hardware, as "Scan for hardware changes" does.</summary>
    public static void Rescan()
    {
        var cr = CM_Locate_DevNodeW(out var root, null, 0); if (cr != CR_SUCCESS) throw WinError.FromCr(cr, "CM_Locate_DevNode");
        cr = CM_Reenumerate_DevNode(root, 1 | 2); if (cr != CR_SUCCESS) throw WinError.FromCr(cr, "CM_Reenumerate_DevNode");
    }

    /// <summary>Turns a device on or off for every hardware profile. Returns true when a restart is needed.</summary>
    public static bool SetEnabled(string id, bool on, nint hwnd)
    {
        using var s = new DevSet(id, hwnd);
        fixed (SP_DEVINFO_DATA* d = &s.Data)
        {
            var p = new SP_PROPCHANGE_PARAMS { cbSize = 8, InstallFunction = DIF_PROPERTYCHANGE, StateChange = on ? DICS_ENABLE : DICS_DISABLE, Scope = DICS_FLAG_GLOBAL };
            if (!SetupDiSetClassInstallParamsW(s.Set, d, &p, (uint)sizeof(SP_PROPCHANGE_PARAMS)) || !SetupDiCallClassInstaller(DIF_PROPERTYCHANGE, s.Set, d)) throw WinError.Last("DIF_PROPERTYCHANGE");
            if (on)
            {
                // It can also be off in the current hardware profile only. That second call may find nothing to do.
                p.Scope = DICS_FLAG_CONFIGSPECIFIC;
                if (SetupDiSetClassInstallParamsW(s.Set, d, &p, (uint)sizeof(SP_PROPCHANGE_PARAMS))) SetupDiCallClassInstaller(DIF_PROPERTYCHANGE, s.Set, d);
            }
        }
        return s.NeedsRestart();
    }

    /// <summary>Removes the device and the devices under it. Returns true when a restart is needed.</summary>
    public static bool Uninstall(string id, nint hwnd)
    {
        using var s = new DevSet(id, hwnd);
        fixed (SP_DEVINFO_DATA* d = &s.Data) return DiUninstallDevice(hwnd, s.Set, d, 0, out var reboot) ? reboot : throw WinError.Last("DiUninstallDevice");
    }

    public static string StatusText(Device d)
    {
        if (d.Problem == 0) return (d.Status & DN_NEED_RESTART) != 0 ? "This device is working, but you must restart your computer for changes to take effect." : "This device is working properly.";
        var text = ProblemText(d);
        var st = d.Present ? Props.Get(d.DevInst, Keys.ProblemStatus)?.U32 ?? 0 : 0;
        return st == 0 ? text : text + "\r\n\r\n" + string.Join("\r\n", PropValue.NtText(st).Append($"(0x{st:X8})"));
    }

    static string ProblemText(Device d)
    {
        try
        {
            // Windows' own wording, in the user's language.
            var buf = stackalloc char[2048]; var n = DeviceProblemTextW(0, d.DevInst, d.Problem, buf, 2048);
            if (n > 0 && n < 2048) { var s = new string(buf).Trim(); if (s.Length > 0) return s.Contains(d.Problem.ToString()) ? s : $"{s} (Code {d.Problem})"; }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
        return $"{ProblemCodes.Text(d.Problem)} (Code {d.Problem})";
    }
}

/// <summary>Short descriptions, used only if Windows doesn't give its own text.</summary>
public static class ProblemCodes
{
    public static string Text(uint p) => p switch
    {
        1 => "This device is not set up correctly.", 3 => "The driver may be damaged, or the computer is low on memory.", 9 => "The device reports an identity Windows does not recognize.",
        10 => "This device cannot start.", 12 => "This device cannot find enough free resources to use.", 14 => "This device needs a restart of the computer to work properly.", 16 => "Windows cannot identify all the resources this device uses.",
        18 => "The drivers for this device need to be reinstalled.", 19 => "The device's settings in the registry are incomplete or damaged.", 21 => "Windows is removing this device.", 22 => "This device is disabled.",
        24 => "This device is not present, is not working properly, or does not have all its drivers.", 28 => "The drivers for this device are not installed.", 29 => "The device's firmware did not give it the resources it needs.",
        31 => "Windows cannot load the drivers this device needs.", 32 => "The service for this device's driver is turned off.", 33 => "Windows cannot tell which resources this device needs.", 34 => "Windows cannot work out this device's settings.",
        35 => "The computer's firmware has too little information about this device.", 36 => "The device asks for a PCI interrupt but is set for an ISA one, or the reverse.", 37 => "The driver returned a failure when it started.", 38 => "An earlier copy of the driver is still in memory.",
        39 => "The driver may be damaged or missing.", 40 => "The driver's service key in the registry is missing or wrong.", 41 => "The driver loaded, but Windows cannot find the device.", 42 => "A duplicate of this device is already running.",
        43 => "Windows stopped this device because it reported problems.", 44 => "An application or service shut down this device.", 45 => "This device is not connected to the computer.", 46 => "Windows is shutting down, so this device is not available.",
        47 => "The device is ready for safe removal but is still connected.", 48 => "The driver is blocked because it is known to cause problems.", 49 => "The registry's system hive is too large to start new devices.", 50 => "Windows cannot apply all of this device's properties.",
        51 => "This device is waiting for another device to start.", 52 => "Windows cannot verify the driver's digital signature.", 53 => "This device is reserved for the Windows kernel debugger.", 54 => "This device failed and is being reset.",
        55 => "This device is blocked while the computer is locked.", 56 => "Windows is still setting up the class configuration for this device.", 57 => "This device could not be assigned to a virtual machine.",
        _ => "This device has a problem."
    };
}
