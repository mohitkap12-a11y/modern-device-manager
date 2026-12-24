using System.Globalization; using System.Runtime.InteropServices; using System.Text;
using static ModernDeviceManager.Core.Native;
namespace ModernDeviceManager.Core;

public static class Keys
{
    static readonly Guid Dev = new("a45c254e-df1c-4efd-8020-67d146a850e0"), Rel = new("4340a6c5-93fa-4706-972c-7b648008a5a7"), Drv = new("a8b865dd-2e3d-4094-ad97-e593a70c75d6"),
        Date = new("83da6326-97a6-4088-9453-a1923f573b29"), Cls = new("259abffc-50a7-47ce-af08-68c9a7d73366");
    public static readonly DEVPROPKEY DeviceDesc = new(Dev, 2), HardwareIds = new(Dev, 3), CompatibleIds = new(Dev, 4), Service = new(Dev, 6), Class = new(Dev, 9), ClassGuid = new(Dev, 10), Driver = new(Dev, 11), ConfigFlags = new(Dev, 12),
        Manufacturer = new(Dev, 13), FriendlyName = new(Dev, 14), LocationInfo = new(Dev, 15), UpperFilters = new(Dev, 19), LowerFilters = new(Dev, 20), Capabilities = new(Dev, 17), Enumerator = new(Dev, 24), PowerData = new(Dev, 32), LocationPaths = new(Dev, 37), UINumber = new(Dev, 18),
        ProblemStatus = new(Rel, 12), Status = new(Rel, 2), Parent = new(Rel, 8), InstallDate = new(Date, 100),
        ContainerId = new(new("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), 2),
        DriverDate = new(Drv, 2), DriverVersion = new(Drv, 3), DriverDesc = new(Drv, 4), DriverInf = new(Drv, 5), DriverSection = new(Drv, 6), MatchingId = new(Drv, 8), DriverProvider = new(Drv, 9), DriverRank = new(Drv, 14),
        ClassName = new(Cls, 2), ClassId = new(Cls, 3), ClassNoDisplay = new(Cls, 8), ClassUpper = new(Cls, 19), 
        ContainerName = new(new("656a3bb3-ecc0-43fd-8477-4ae0404a96cd"), 12288);
}

/// <summary>A raw unified device property, with the same kind of text form the Details page shows.</summary>
public readonly record struct PropValue(uint Type, byte[] Data)
{
    public string? Str => (Type & 0xFFF) is 0x12 or 0x19 or 0x14 ? Encoding.Unicode.GetString(Data).TrimEnd('\0') : null;
    public string[] StrList => (Type & 0x2000) != 0 ? Encoding.Unicode.GetString(Data).Split('\0', StringSplitOptions.RemoveEmptyEntries) : Str is { } s ? [s] : [];
    public Guid? Guid => (Type & 0xFFF) == 0x0D && Data.Length >= 16 ? new Guid(Data.AsSpan(0, 16)) : null;
    public uint? U32 => Data.Length >= 4 && (Type & 0xFFF) is 0x06 or 0x07 or 0x17 or 0x18 ? BitConverter.ToUInt32(Data) : null;
    public bool? Bool => Type == 0x11 && Data.Length > 0 ? Data[0] != 0 : null;
    public DateTime? Date { get { if (Type != 0x10 || Data.Length < 8) return null; try { return DateTime.FromFileTimeUtc(BitConverter.ToInt64(Data)); } catch { return null; } } }

    /// <summary>One line per value.</summary>
    public string[] Lines(DEVPROPKEY key)
    {
        var baseType = Type & 0xFFF; var mod = Type & 0xF000; var c = CultureInfo.CurrentCulture;
        try
        {
            if (mod == 0x2000) return StrList; // string or security descriptor list
            if (mod == 0x1000 && baseType is not 0x03)
            {
                int sz = baseType switch { 2 => 1, 4 or 5 => 2, 6 or 7 or 0x0A or 0x17 or 0x18 => 4, 8 or 9 or 0x0B or 0x0E or 0x0F or 0x10 => 8, 0x0C or 0x0D => 16, 0x11 => 1, 0x15 => 20, _ => 0 };
                if (sz == 0) return [Hex(Data)];
                var self = this; return [.. Enumerable.Range(0, Data.Length / sz).SelectMany(i => new PropValue(baseType, self.Data.AsSpan(i * sz, sz).ToArray()).Lines(key))];
            }
            return baseType switch
            {
                0 => ["(empty)"], 1 => ["(null)"],
                2 => [((sbyte)Data[0]).ToString(c)], 3 when mod == 0 => [Data[0].ToString("X2")], 4 => [BitConverter.ToInt16(Data).ToString(c)], 5 => [BitConverter.ToUInt16(Data).ToString("X4")],
                6 => [BitConverter.ToInt32(Data).ToString(c)], 7 => Describe(key, BitConverter.ToUInt32(Data)),
                8 => [BitConverter.ToInt64(Data).ToString(c)], 9 => [BitConverter.ToUInt64(Data).ToString("X16")],
                0x0A => [BitConverter.ToSingle(Data).ToString(c)], 0x0B => [BitConverter.ToDouble(Data).ToString(c)],
                0x0D => [new Guid(Data).ToString("B")], 0x10 => [Date?.ToLocalTime().ToString("G", c) ?? Hex(Data)], 0x11 => [Data[0] != 0 ? "TRUE" : "FALSE"],
                0x12 or 0x14 or 0x19 => [Str!], 0x15 => [$"{new Guid(Data.AsSpan(0, 16)):B}[{BitConverter.ToUInt32(Data, 16)}]"],
                0x17 => [WinError.Text(BitConverter.ToUInt32(Data))], 0x18 => [$"0x{BitConverter.ToUInt32(Data):X8}", .. NtText(BitConverter.ToUInt32(Data))],
                _ => [Hex(Data)]
            };
        }
        catch (ArgumentException) { return [Hex(Data)]; }
    }

    public static string[] NtText(uint st) { if (st == 0) return []; var e = RtlNtStatusToDosError(st); return e == 0x13D ? [] : [new System.ComponentModel.Win32Exception((int)e).Message.Trim()]; }
    static string Hex(byte[] d) => string.Join(' ', d.Take(1024).Select(b => b.ToString("X2")));

    static string[] Describe(DEVPROPKEY key, uint v)
    {
        (uint, string)[]? flags = null;
        if (key.Equals(Keys.Capabilities)) flags = [(1, "CM_DEVCAP_LOCKSUPPORTED"), (2, "CM_DEVCAP_EJECTSUPPORTED"), (4, "CM_DEVCAP_REMOVABLE"), (8, "CM_DEVCAP_DOCKDEVICE"), (0x10, "CM_DEVCAP_UNIQUEID"), (0x20, "CM_DEVCAP_SILENTINSTALL"), (0x40, "CM_DEVCAP_RAWDEVICEOK"), (0x80, "CM_DEVCAP_SURPRISEREMOVALOK"), (0x100, "CM_DEVCAP_HARDWAREDISABLED"), (0x200, "CM_DEVCAP_NONDYNAMIC"), (0x400, "CM_DEVCAP_SECUREDEVICE")];
        else if (key.Equals(Keys.ConfigFlags)) flags = [(1, "CONFIGFLAG_DISABLED"), (2, "CONFIGFLAG_REMOVED"), (4, "CONFIGFLAG_MANUAL_INSTALL"), (8, "CONFIGFLAG_IGNORE_BOOT_LC"), (0x10, "CONFIGFLAG_NET_BOOT"), (0x20, "CONFIGFLAG_REINSTALL"), (0x40, "CONFIGFLAG_FAILEDINSTALL"), (0x80, "CONFIGFLAG_CANTSTOPACHILD"), (0x100, "CONFIGFLAG_OKREMOVEROM"), (0x200, "CONFIGFLAG_NOREMOVEEXIT"), (0x400, "CONFIGFLAG_FINISH_INSTALL"), (0x800, "CONFIGFLAG_NEEDS_FORCED_CONFIG"), (0x1000, "CONFIGFLAG_NETBOOT_CARD"), (0x2000, "CONFIGFLAG_PARTIAL_LOG_CONF"), (0x4000, "CONFIGFLAG_SUPPRESS_SURPRISE"), (0x8000, "CONFIGFLAG_VERIFY_HARDWARE"), (0x10000, "CONFIGFLAG_FINISHINSTALL_UI"), (0x20000, "CONFIGFLAG_FINISHINSTALL_ACTION"), (0x40000, "CONFIGFLAG_BOOT_DEVICE"), (0x80000, "CONFIGFLAG_NEEDS_CLASS_CONFIG")];
        else if (key.Equals(Keys.Status)) flags = [(1, "DN_ROOT_ENUMERATED"), (2, "DN_DRIVER_LOADED"), (4, "DN_ENUM_LOADED"), (8, "DN_STARTED"), (0x10, "DN_MANUAL"), (0x40, "DN_DRIVER_BLOCKED"), (0x100, "DN_NEED_RESTART"), (0x200, "DN_CHILD_WITH_INVALID_ID"), (0x400, "DN_HAS_PROBLEM"), (0x800, "DN_FILTERED"), (0x1000, "DN_LEGACY_DRIVER"), (0x2000, "DN_DISABLEABLE"), (0x4000, "DN_REMOVABLE"), (0x8000, "DN_PRIVATE_PROBLEM"), (0x40000, "DN_WILL_BE_REMOVED"), (0x800000, "DN_NT_ENUMERATOR"), (0x1000000, "DN_NT_DRIVER"), (0x2000000, "DN_DEVICE_DISCONNECTED"), (0x4000000, "DN_ARM_WAKEUP"), (0x40000000, "DN_NO_SHOW_IN_DM")];
        string[] head = [v.ToString("X8")];
        return flags == null ? head : [.. head, .. flags.Where(f => (v & f.Item1) != 0).Select(f => f.Item2)];
    }
}

public static partial class PropertyNames
{
    static readonly Dictionary<DEVPROPKEY, string> Map = Build();
    static Dictionary<DEVPROPKEY, string> Build() { var m = new Dictionary<DEVPROPKEY, string>(); foreach (var (f, p, n) in Known) m.TryAdd(new(new Guid(f), p), n); return m; }
    public static string Name(DEVPROPKEY k) => Map.TryGetValue(k, out var n) ? n : $"{k.Fmtid:B}[{k.Pid}]";
}

public static unsafe class Props
{
    public static PropValue? Get(uint devInst, in DEVPROPKEY key)
    {
        uint size = 0; var cr = CM_Get_DevNode_PropertyW(devInst, key, out var type, null, ref size, 0);
        if (cr != CR_BUFFER_SMALL && cr != CR_SUCCESS || size == 0) return null;
        var b = new byte[size]; fixed (byte* p = b) cr = CM_Get_DevNode_PropertyW(devInst, key, out type, p, ref size, 0);
        return cr == CR_SUCCESS ? new(type, b) : null;
    }
    public static string? Str(uint devInst, in DEVPROPKEY key) { var s = Get(devInst, key)?.Str; return string.IsNullOrWhiteSpace(s) ? null : Resolve(s); }
    /// <summary>Some INF strings are stored as "@file,-id;text".</summary>
    public static string Resolve(string s)
    {
        if (!s.StartsWith('@')) return s;
        var buf = stackalloc char[1024];
        if (SHLoadIndirectString(s, buf, 1024, 0) == 0) return new string(buf);
        var i = s.LastIndexOf(';'); return i >= 0 ? s[(i + 1)..] : s;
    }
    public static PropValue? GetClass(in Guid cls, in DEVPROPKEY key)
    {
        uint size = 0, type; int cr;
        try { cr = CM_Get_Class_PropertyW(cls, key, out type, null, ref size, 0); } catch (Exception e) when (e is EntryPointNotFoundException or DllNotFoundException) { return null; }
        if (cr != CR_BUFFER_SMALL && cr != CR_SUCCESS || size == 0) return null;
        var b = new byte[size]; fixed (byte* p = b) cr = CM_Get_Class_PropertyW(cls, key, out type, p, ref size, 0);
        return cr == CR_SUCCESS ? new(type, b) : null;
    }
    public static List<(DEVPROPKEY Key, string Name, PropValue Value)> All(uint devInst)
    {
        uint n = 0; CM_Get_DevNode_Property_Keys(devInst, null, ref n, 0); if (n == 0) return [];
        var k = new DEVPROPKEY[n]; fixed (DEVPROPKEY* p = k) if (CM_Get_DevNode_Property_Keys(devInst, p, ref n, 0) != CR_SUCCESS) return [];
        return Collect(k.Take((int)n), key => Get(devInst, key));
    }
    public static List<(DEVPROPKEY Key, string Name, PropValue Value)> AllClass(Guid cls)
    {
        uint n = 0; CM_Get_Class_Property_Keys(cls, null, ref n, 0); if (n == 0) return [];
        var k = new DEVPROPKEY[n]; fixed (DEVPROPKEY* p = k) if (CM_Get_Class_Property_Keys(cls, p, ref n, 0) != CR_SUCCESS) return [];
        return Collect(k.Take((int)n), key => GetClass(cls, key));
    }
    static List<(DEVPROPKEY, string, PropValue)> Collect(IEnumerable<DEVPROPKEY> keys, Func<DEVPROPKEY, PropValue?> get)
    {
        var l = new List<(DEVPROPKEY K, string N, PropValue V)>();
        foreach (var k in keys.Distinct()) if (get(k) is { } v) l.Add((k, PropertyNames.Name(k), v));
        return [.. l.OrderBy(x => x.K.Equals(Keys.DeviceDesc) ? 0 : x.N.StartsWith('{') ? 2 : 1).ThenBy(x => x.N, StringComparer.CurrentCultureIgnoreCase)];
    }
    public static string? ContainerName(Guid id)
    {
        try
        {
            var key = new DEVPROPCOMPKEY { Key = Keys.ContainerName };
            var hr = DevGetObjectProperties(2, id.ToString("B"), 0, 1, &key, out var n, out var props); // 2 = DevObjectTypeDeviceContainer
            if (hr < 0 || props == null) return null;
            try { return n > 0 && props[0].Type == 0x12 && props[0].Buffer != 0 ? Marshal.PtrToStringUni(props[0].Buffer) : null; }
            finally { DevFreeObjectProperties(n, props); }
        }
        catch (Exception e) when (e is EntryPointNotFoundException or DllNotFoundException) { return null; }
    }
}
