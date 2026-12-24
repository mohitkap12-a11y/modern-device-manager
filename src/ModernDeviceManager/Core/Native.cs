using System.Runtime.InteropServices;
namespace ModernDeviceManager.Core;

/// <summary>Windows device APIs: cfgmgr32, setupapi and newdev. Layouts follow the Windows SDK 10.0.26100 headers for 64-bit builds.</summary>
public static unsafe class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct DEVPROPKEY(Guid f, uint p) : IEquatable<DEVPROPKEY>
    {
        public Guid Fmtid = f; public uint Pid = p;
        public readonly bool Equals(DEVPROPKEY o) => Fmtid == o.Fmtid && Pid == o.Pid;
        public override readonly bool Equals(object? o) => o is DEVPROPKEY k && Equals(k);
        public override readonly int GetHashCode() => HashCode.Combine(Fmtid, Pid);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    public struct SP_DEVINFO_DATA { public uint cbSize; public Guid ClassGuid; public uint DevInst; public nint Reserved; }

    [StructLayout(LayoutKind.Sequential, Pack = 8, CharSet = CharSet.Unicode)]
    public struct SP_DEVINSTALL_PARAMS
    {
        public uint cbSize, Flags, FlagsEx; public nint hwndParent, InstallMsgHandler, InstallMsgHandlerContext, FileQueue, ClassInstallReserved;
        public uint Reserved; public fixed char DriverPath[260];
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    public struct SP_PROPCHANGE_PARAMS { public uint cbSize, InstallFunction, StateChange, Scope, HwProfile; }

    [StructLayout(LayoutKind.Sequential, Pack = 8, CharSet = CharSet.Unicode)]
    public struct SP_DRVINFO_DATA
    {
        public uint cbSize, DriverType; public nint Reserved;
        public fixed char Description[256]; public fixed char MfgName[256]; public fixed char ProviderName[256];
        public System.Runtime.InteropServices.ComTypes.FILETIME DriverDate; public ulong DriverVersion;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8, CharSet = CharSet.Unicode)]
    public struct SP_DRVINFO_DETAIL_DATA
    {
        public uint cbSize; public System.Runtime.InteropServices.ComTypes.FILETIME InfDate; public uint CompatIDsOffset, CompatIDsLength; public nint Reserved;
        public fixed char SectionName[256]; public fixed char InfFileName[260]; public fixed char DrvDescription[256]; public fixed char HardwareID[1];
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    public struct SP_DRVINSTALL_PARAMS { public uint cbSize, Rank, Flags; public nint PrivateData; public uint Reserved; }

    [StructLayout(LayoutKind.Sequential, Pack = 8, CharSet = CharSet.Unicode)]
    public struct SP_INF_SIGNER_INFO { public uint cbSize; public fixed char CatalogFile[260]; public fixed char DigitalSigner[260]; public fixed char DigitalSignerVersion[260]; public uint SignerScore; }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    public struct SP_CLASSIMAGELIST_DATA { public uint cbSize; public nint ImageList; public nint Reserved; }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    public struct SP_PROPSHEETPAGE_REQUEST { public uint cbSize, PageRequested; public nint DeviceInfoSet; public SP_DEVINFO_DATA* DeviceInfoData; }

    [StructLayout(LayoutKind.Sequential)]
    public struct PROPSHEETHEADER
    {
        public uint dwSize, dwFlags; public nint hwndParent, hInstance, hIcon, pszCaption; public uint nPages; public nint nStartPage; public nint* phpage; public nint pfnCallback;
        public nint hbmWatermark, hplWatermark, hbmHeader;
    }

    // cfgmgr32.h declares these with byte packing.
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct MEM_DES { public uint Count, Type; public ulong Base, End; public uint Flags, Reserved; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct IO_DES { public uint Count, Type; public ulong Base, End; public uint Flags; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct DMA_DES { public uint Count, Type, Flags, Chan; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct IRQ_DES { public uint Count, Type; public ushort Flags, Group; public uint Num; public ulong Affinity; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BUS_DES { public uint Count, Type, Flags, Base, End; }

    [StructLayout(LayoutKind.Sequential)] public struct DEVPROPCOMPKEY { public DEVPROPKEY Key; public uint Store; public nint Locale; }
    [StructLayout(LayoutKind.Sequential)] public struct DEVPROPERTY { public DEVPROPCOMPKEY CompKey; public uint Type, Size; public nint Buffer; }

    public const uint DIGCF_PRESENT = 2, DIGCF_ALLCLASSES = 4;
    public const uint DIF_PROPERTYCHANGE = 0x12, DIF_INSTALLDEVICEFILES = 0x15, DIF_REGISTERDEVICE = 0x19, DIF_REMOVE = 5;
    public const uint DICS_ENABLE = 1, DICS_DISABLE = 2, DICS_PROPCHANGE = 3, DICS_FLAG_GLOBAL = 1, DICS_FLAG_CONFIGSPECIFIC = 2;
    public const uint DI_NOVCP = 8, DI_NEEDRESTART = 0x80, DI_NEEDREBOOT = 0x100, DI_ENUMSINGLEINF = 0x10000, DI_NOFILECOPY = 0x1000000, DI_QUIETINSTALL = 0x800000;
    public const uint DI_FLAGSEX_ALLOWEXCLUDEDDRVS = 0x800, DI_FLAGSEX_INSTALLEDDRIVER = 0x4000000, DI_FLAGSEX_RECURSIVESEARCH = 0x40000000, DI_FLAGSEX_SEARCH_PUBLISHED_INFS = 0x80000000;
    public const uint SPDIT_CLASSDRIVER = 1, SPDIT_COMPATDRIVER = 2, DNF_INSTALLEDDRIVER = 0x40000, DNF_INF_IS_SIGNED = 0x2000, DNF_BAD_DRIVER = 0x800, DNF_AUTHENTICODE_SIGNED = 0x20000;
    public const uint DN_HAS_PROBLEM = 0x400, DN_DISABLEABLE = 0x2000, DN_REMOVABLE = 0x4000, DN_NO_SHOW_IN_DM = 0x40000000, DN_STARTED = 8, DN_NEED_RESTART = 0x100, DN_DRIVER_LOADED = 2, DN_ROOT_ENUMERATED = 1, DN_PRIVATE_PROBLEM = 0x8000;
    public const int CR_SUCCESS = 0, CR_BUFFER_SMALL = 0x1A, CR_NO_SUCH_VALUE = 0x25;
    public const uint ALLOC_LOG_CONF = 2, BOOT_LOG_CONF = 3, FORCED_LOG_CONF = 4;
    public static readonly nint INVALID = -1;

    const string Cfg = "cfgmgr32.dll", Setup = "setupapi.dll", NewDev = "newdev.dll";

    [DllImport(Cfg, CharSet = CharSet.Unicode)] public static extern int CM_Locate_DevNodeW(out uint devInst, string? id, uint flags);
    [DllImport(Cfg)] public static extern int CM_Get_Parent(out uint parent, uint devInst, uint flags);
    [DllImport(Cfg)] public static extern int CM_Get_Child(out uint child, uint devInst, uint flags);
    [DllImport(Cfg)] public static extern int CM_Get_Sibling(out uint sib, uint devInst, uint flags);
    [DllImport(Cfg)] public static extern int CM_Get_DevNode_Status(out uint status, out uint problem, uint devInst, uint flags);
    [DllImport(Cfg, CharSet = CharSet.Unicode)] public static extern int CM_Get_Device_IDW(uint devInst, char* buf, uint len, uint flags);
    [DllImport(Cfg)] public static extern int CM_Get_Device_ID_Size(out uint len, uint devInst, uint flags);
    [DllImport(Cfg)] public static extern int CM_Reenumerate_DevNode(uint devInst, uint flags);
    [DllImport(Cfg)] public static extern int CM_Get_DevNode_PropertyW(uint devInst, in DEVPROPKEY key, out uint type, byte* buf, ref uint size, uint flags);
    [DllImport(Cfg)] public static extern int CM_Get_DevNode_Property_Keys(uint devInst, DEVPROPKEY* keys, ref uint count, uint flags);
    [DllImport(Cfg)] public static extern int CM_Get_Class_PropertyW(in Guid cls, in DEVPROPKEY key, out uint type, byte* buf, ref uint size, uint flags);
    [DllImport(Cfg)] public static extern int CM_Get_Class_Property_Keys(in Guid cls, DEVPROPKEY* keys, ref uint count, uint flags);
    [DllImport(Cfg)] public static extern int CM_Enumerate_Classes(uint index, out Guid cls, uint flags);
    [DllImport(Cfg)] public static extern int CM_Get_First_Log_Conf(out nint lc, uint devInst, uint flags);
    [DllImport(Cfg)] public static extern int CM_Free_Log_Conf_Handle(nint lc);
    [DllImport(Cfg)] public static extern int CM_Get_Next_Res_Des(out nint rd, nint prev, uint forRes, out uint resId, uint flags);
    [DllImport(Cfg)] public static extern int CM_Free_Res_Des_Handle(nint rd);
    [DllImport(Cfg)] public static extern int CM_Get_Res_Des_Data_Size(out uint size, nint rd, uint flags);
    [DllImport(Cfg)] public static extern int CM_Get_Res_Des_Data(nint rd, byte* buf, uint len, uint flags);
    [DllImport(Cfg)] public static extern int CM_MapCrToWin32Err(int cr, int def);
    [DllImport("api-ms-win-devices-query-l1-1-0.dll")] public static extern int DevGetObjectProperties(int objType, [MarshalAs(UnmanagedType.LPWStr)] string id, uint flags, uint n, DEVPROPCOMPKEY* keys, out uint count, out DEVPROPERTY* props);
    [DllImport("api-ms-win-devices-query-l1-1-0.dll")] public static extern void DevFreeObjectProperties(uint count, DEVPROPERTY* props);

    [DllImport(Setup, SetLastError = true, CharSet = CharSet.Unicode)] public static extern nint SetupDiGetClassDevsW(Guid* cls, string? enumerator, nint hwnd, uint flags);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiEnumDeviceInfo(nint set, uint i, ref SP_DEVINFO_DATA d);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiDestroyDeviceInfoList(nint set);
    [DllImport(Setup, SetLastError = true)] public static extern nint SetupDiCreateDeviceInfoList(Guid* cls, nint hwnd);
    [DllImport(Setup, SetLastError = true, CharSet = CharSet.Unicode)] public static extern bool SetupDiOpenDeviceInfoW(nint set, string id, nint hwnd, uint flags, ref SP_DEVINFO_DATA d);
    [DllImport(Setup, SetLastError = true, CharSet = CharSet.Unicode)] public static extern bool SetupDiCreateDeviceInfoW(nint set, string name, in Guid cls, string? desc, nint hwnd, uint flags, ref SP_DEVINFO_DATA d);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiSetDeviceRegistryPropertyW(nint set, ref SP_DEVINFO_DATA d, uint prop, byte* buf, uint size);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiCallClassInstaller(uint fn, nint set, SP_DEVINFO_DATA* d);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiSetClassInstallParamsW(nint set, SP_DEVINFO_DATA* d, void* p, uint size);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiGetDeviceInstallParamsW(nint set, SP_DEVINFO_DATA* d, ref SP_DEVINSTALL_PARAMS p);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiSetDeviceInstallParamsW(nint set, SP_DEVINFO_DATA* d, in SP_DEVINSTALL_PARAMS p);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiBuildDriverInfoList(nint set, SP_DEVINFO_DATA* d, uint type);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiDestroyDriverInfoList(nint set, SP_DEVINFO_DATA* d, uint type);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiEnumDriverInfoW(nint set, SP_DEVINFO_DATA* d, uint type, uint i, ref SP_DRVINFO_DATA drv);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiGetDriverInfoDetailW(nint set, SP_DEVINFO_DATA* d, SP_DRVINFO_DATA* drv, SP_DRVINFO_DETAIL_DATA* det, uint size, out uint need);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiGetDriverInstallParamsW(nint set, SP_DEVINFO_DATA* d, SP_DRVINFO_DATA* drv, ref SP_DRVINSTALL_PARAMS p);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiSetSelectedDriverW(nint set, SP_DEVINFO_DATA* d, SP_DRVINFO_DATA* drv);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiLoadDeviceIcon(nint set, ref SP_DEVINFO_DATA d, uint cx, uint cy, uint flags, out nint icon);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiLoadClassIcon(in Guid cls, out nint icon, out int mini);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiGetClassImageList(ref SP_CLASSIMAGELIST_DATA d);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiGetClassImageIndex(ref SP_CLASSIMAGELIST_DATA d, in Guid cls, out int index);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiDestroyClassImageList(ref SP_CLASSIMAGELIST_DATA d);
    [DllImport(Setup, SetLastError = true, CharSet = CharSet.Unicode)] public static extern bool SetupDiGetINFClassW(string inf, out Guid cls, char* name, uint size, out uint need);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiGetClassDescriptionW(in Guid cls, char* buf, uint size, out uint need);
    [DllImport(Setup, SetLastError = true, CharSet = CharSet.Unicode)] public static extern bool SetupVerifyInfFileW(string inf, nint alt, ref SP_INF_SIGNER_INFO info);
    [DllImport(Setup, SetLastError = true, CharSet = CharSet.Unicode)] public static extern bool SetupCopyOEMInfW(string src, string? loc, uint media, uint style, char* dest, uint size, out uint need, out char* component);
    [DllImport(Setup, SetLastError = true, CharSet = CharSet.Unicode)] public static extern bool SetupUninstallOEMInfW(string inf, uint flags, nint reserved);
    [DllImport(Setup, SetLastError = true, CharSet = CharSet.Unicode)] public static extern nint SetupOpenInfFileW(string file, string? cls, uint style, out uint line);
    [DllImport(Setup)] public static extern void SetupCloseInfFile(nint inf);
    [DllImport(Setup, SetLastError = true, CharSet = CharSet.Unicode)] public static extern bool SetupGetLineTextW(nint ctx, nint inf, string section, string key, char* buf, uint size, out uint need);
    [DllImport(Setup, SetLastError = true)] public static extern nint SetupOpenFileQueue();
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupCloseFileQueue(nint q);
    public delegate uint FileCallback(nint ctx, uint notification, nint p1, nint p2);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupScanFileQueueW(nint q, uint flags, nint hwnd, FileCallback cb, nint ctx, out uint result);
    [DllImport(Setup, SetLastError = true)] public static extern bool SetupDiGetClassDevPropertySheetsW(nint set, SP_DEVINFO_DATA* d, PROPSHEETHEADER* h, uint listSize, uint* required, uint flags);

    [DllImport(NewDev, SetLastError = true)] public static extern bool DiInstallDevice(nint hwnd, nint set, SP_DEVINFO_DATA* d, SP_DRVINFO_DATA* drv, uint flags, out bool reboot);
    [DllImport(NewDev, SetLastError = true, CharSet = CharSet.Unicode)] public static extern bool DiInstallDriverW(nint hwnd, string inf, uint flags, out bool reboot);
    [DllImport(NewDev, SetLastError = true)] public static extern bool DiUninstallDevice(nint hwnd, nint set, SP_DEVINFO_DATA* d, uint flags, out bool reboot);
    [DllImport(NewDev, SetLastError = true, CharSet = CharSet.Unicode)] public static extern bool DiUninstallDriverW(nint hwnd, string inf, uint flags, out bool reboot);
    [DllImport(NewDev, SetLastError = true)] public static extern bool DiRollbackDriver(nint set, SP_DEVINFO_DATA* d, nint hwnd, uint flags, out bool reboot);
    [DllImport(NewDev, SetLastError = true)] public static extern bool DiShowUpdateDevice(nint hwnd, nint set, SP_DEVINFO_DATA* d, uint flags, out bool reboot);

    [DllImport("devmgr.dll", CharSet = CharSet.Unicode)] public static extern uint DeviceProblemTextW(nint machine, uint devInst, uint problem, char* buf, uint size);
    [DllImport("comctl32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern nint PropertySheetW(PROPSHEETHEADER* h);
    [DllImport("comctl32.dll")] public static extern bool DestroyPropertySheetPage(nint page);
    [DllImport("comctl32.dll")] public static extern nint ImageList_GetIcon(nint list, int i, uint flags);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(nint icon);
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] public static extern int SHLoadIndirectString(string src, char* buf, uint size, nint reserved);
    [DllImport("ntdll.dll")] public static extern uint RtlNtStatusToDosError(uint status);

    public static SP_DEVINFO_DATA NewDevInfo() => new() { cbSize = (uint)sizeof(SP_DEVINFO_DATA) };
    public static SP_DRVINFO_DATA NewDrvInfo() => new() { cbSize = (uint)sizeof(SP_DRVINFO_DATA) };
    public static SP_DEVINSTALL_PARAMS NewInstallParams() => new() { cbSize = (uint)sizeof(SP_DEVINSTALL_PARAMS) };
}

/// <summary>A device information set holding one device, closed on dispose.</summary>
public sealed unsafe class DevSet : IDisposable
{
    public readonly nint Set; public Native.SP_DEVINFO_DATA Data = Native.NewDevInfo();
    public DevSet(string instanceId, nint hwnd = 0)
    {
        Set = Native.SetupDiCreateDeviceInfoList(null, hwnd);
        if (Set == Native.INVALID) throw WinError.Last("SetupDiCreateDeviceInfoList");
        if (!Native.SetupDiOpenDeviceInfoW(Set, instanceId, hwnd, 0, ref Data)) { var e = WinError.Last("SetupDiOpenDeviceInfo"); Native.SetupDiDestroyDeviceInfoList(Set); throw e; }
    }
    public void Dispose() => Native.SetupDiDestroyDeviceInfoList(Set);

    /// <summary>The class installer leaves a note here when the change needs a restart.</summary>
    public bool NeedsRestart()
    {
        var p = Native.NewInstallParams();
        fixed (Native.SP_DEVINFO_DATA* d = &Data) return Native.SetupDiGetDeviceInstallParamsW(Set, d, ref p) && (p.Flags & (Native.DI_NEEDREBOOT | Native.DI_NEEDRESTART)) != 0;
    }
}

public sealed class DeviceException(string message, uint code) : Exception(message) { public uint Code { get; } = code; }

public static class WinError
{
    public static DeviceException Last(string call) => From((uint)Marshal.GetLastPInvokeError(), call);
    public static DeviceException FromCr(int cr, string call) => From((uint)Native.CM_MapCrToWin32Err(cr, 0x1F), call);
    public static DeviceException From(uint e, string call) => new(Text(e), e);

    public static string Text(uint e)
    {
        // SetupAPI's own errors (0xE000xxxx) are in the system message table as HRESULTs 0x800Fxxxx.
        var id = (e & 0xFFFF0000) == 0xE0000000 ? 0x800F0000 | (e & 0xFFFF) : e;
        var t = new System.ComponentModel.Win32Exception(unchecked((int)id)).Message.Trim();
        return $"{t} ({(e > 0xFFFF ? "0x" + e.ToString("X8") : "error " + e)})";
    }
}
