using System.Diagnostics; using System.Globalization; using System.Runtime.InteropServices; using System.Text;
using static ModernDeviceManager.Core.Native;
namespace ModernDeviceManager.Core;

/// <summary>A driver package Windows knows about, named by its published INF (for example oem12.inf).</summary>
public sealed record DriverPackage(string Inf, string OriginalName, Guid ClassGuid, string Provider, string Version, DateTime? Date)
{
    public bool IsOem => Inf.StartsWith("oem", StringComparison.OrdinalIgnoreCase) && Inf.Length > 7 && char.IsDigit(Inf[3]);
    public string Path => System.IO.Path.Combine(Drivers.InfFolder, Inf);
    public string Text => OriginalName.Equals(Inf, StringComparison.OrdinalIgnoreCase) ? $"{Inf} ({Provider})" : $"{OriginalName} ({Inf}, {Provider})";
}

/// <summary>One driver that could be put on a device.</summary>
public sealed record DriverChoice(string Description, string Manufacturer, string Provider, DateTime? Date, string Version, string InfPath, string Section, bool Signed, bool Installed, uint Rank)
{
    public string Text => $"{Description} Version: {Version} [{Date?.ToShortDateString() ?? "no date"}]";
    public override string ToString() => $"{Description}, {Manufacturer}, version {Version}{(Installed ? ", in use now" : "")}";
}

public sealed record DriverFile(string Path, string Provider, string Version, string Copyright) { public override string ToString() => Path; }

public static unsafe class Drivers
{
    public static readonly string InfFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF");
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool SetupGetInfDriverStoreLocationW(string file, nint alt, string? locale, char* buf, uint size, out uint need);

    static string S(char* p, int max) { var s = new ReadOnlySpan<char>(p, max); var i = s.IndexOf('\0'); return new string(i < 0 ? s : s[..i]); }
    static string Ver(ulong v) => $"{v >> 48}.{(v >> 32) & 0xFFFF}.{(v >> 16) & 0xFFFF}.{v & 0xFFFF}";

    // ---------- packages ----------
    public static DriverPackage? Package(string inf)
    {
        var name = Path.GetFileName(inf); var path = Path.IsPathRooted(inf) ? inf : Path.Combine(InfFolder, name);
        if (!File.Exists(path)) return null;
        var h = SetupOpenInfFileW(path, null, 2, out _); if (h == INVALID) return null;
        try
        {
            string Line(string k) { var b = stackalloc char[512]; return SetupGetLineTextW(0, h, "Version", k, b, 512, out _) ? new string(b).Trim() : ""; }
            var dv = Line("DriverVer").Split(',', 2, StringSplitOptions.TrimEntries); var original = name;
            var buf = stackalloc char[520];
            if (SetupGetInfDriverStoreLocationW(path, 0, null, buf, 520, out _)) original = Path.GetFileName(new string(buf));
            return new(name, original, Guid.TryParse(Line("ClassGuid"), out var g) ? g : Guid.Empty, Line("Provider") is { Length: > 0 } p ? p : "Unknown", dv.Length > 1 ? dv[1] : "",
                DateTime.TryParse(dv[0], CultureInfo.InvariantCulture, out var dt) ? dt : null);
        }
        finally { SetupCloseInfFile(h); }
    }

    /// <summary>Added packages, plus the ones that came with Windows and are in use (or all of them).</summary>
    public static List<DriverPackage> Packages(IEnumerable<string> inUse, bool all)
    {
        var names = Directory.EnumerateFiles(InfFolder, all ? "*.inf" : "oem*.inf").Select(x => Path.GetFileName(x)!).Concat(inUse).Distinct(StringComparer.OrdinalIgnoreCase);
        var l = new List<DriverPackage>(); var gate = new object();
        Parallel.ForEach(names, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n => { if (Package(n) is { } p && p.ClassGuid != Guid.Empty) lock (gate) l.Add(p); });
        return [.. l.OrderBy(x => x.OriginalName, StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.Inf)];
    }

    /// <summary>Adds a package to the driver store and puts it on matching devices. Returns true when a restart is needed.</summary>
    /// <summary>Returns the name Windows gave the package, such as oem12.inf. A driver that no connected device needs is added all the same.</summary>
    public static (string Inf, bool Restart) Add(string infPath, nint hwnd)
    {
        var ok = DiInstallDriverW(hwnd, infPath, 0, out var r); if (!ok && WinError.Last("DiInstallDriver") is { Code: not 0x103 } e) throw e;
        return (Path.GetFileName(Publish(infPath)), r);
    }

    /// <summary>Takes a package off its devices and deletes it from Windows.</summary>
    public static bool Remove(DriverPackage p, bool uninstallFromDevices, nint hwnd)
    {
        if (uninstallFromDevices) return DiUninstallDriverW(hwnd, p.Path, 0, out var r) ? r : throw WinError.Last("DiUninstallDriver");
        if (!SetupUninstallOEMInfW(p.Inf, 0, 0)) throw WinError.Last("SetupUninstallOEMInf");
        return false;
    }

    public static string Signer(string? inf)
    {
        if (string.IsNullOrEmpty(inf)) return "Not digitally signed";
        var i = new SP_INF_SIGNER_INFO { cbSize = (uint)sizeof(SP_INF_SIGNER_INFO) };
        var ok = SetupVerifyInfFileW(Path.IsPathRooted(inf) ? inf : Path.Combine(InfFolder, inf), 0, ref i);
        // A publisher that is signed but not yet trusted comes back as an error with the name filled in.
        var s = S(i.DigitalSigner, 260); return s.Length > 0 ? s : ok ? "Microsoft Windows" : "Not digitally signed";
    }

    // ---------- choices for one device ----------
    static DriverChoice Read(nint set, SP_DEVINFO_DATA* d, SP_DRVINFO_DATA* v)
    {
        string inf = "", sec = ""; uint need;
        SetupDiGetDriverInfoDetailW(set, d, v, null, 0, out need); need = Math.Max(need, (uint)sizeof(SP_DRVINFO_DETAIL_DATA));
        var b = new byte[need];
        fixed (byte* pb = b) { var det = (SP_DRVINFO_DETAIL_DATA*)pb; det->cbSize = (uint)sizeof(SP_DRVINFO_DETAIL_DATA); if (SetupDiGetDriverInfoDetailW(set, d, v, det, need, out _)) { inf = S(det->InfFileName, 260); sec = S(det->SectionName, 256); } }
        var ip = new SP_DRVINSTALL_PARAMS { cbSize = (uint)sizeof(SP_DRVINSTALL_PARAMS) }; SetupDiGetDriverInstallParamsW(set, d, v, ref ip);
        long ft = ((long)(uint)v->DriverDate.dwHighDateTime << 32) | (uint)v->DriverDate.dwLowDateTime;
        return new(S(v->Description, 256), S(v->MfgName, 256), S(v->ProviderName, 256), ft > 0 ? DateTime.FromFileTimeUtc(ft) : null, Ver(v->DriverVersion), inf, sec, (ip.Flags & (DNF_INF_IS_SIGNED | DNF_AUTHENTICODE_SIGNED)) != 0, (ip.Flags & DNF_INSTALLEDDRIVER) != 0, ip.Rank);
    }

    static List<DriverChoice> Enumerate(nint set, SP_DEVINFO_DATA* d, uint type)
    {
        var l = new List<DriverChoice>(); var v = NewDrvInfo();
        for (uint i = 0; SetupDiEnumDriverInfoW(set, d, type, i, ref v); i++) { var c = v; l.Add(Read(set, d, &c)); }
        return l;
    }

    static void Search(nint set, SP_DEVINFO_DATA* d, string? path, bool recursive, bool singleInf)
    {
        var p = NewInstallParams(); if (!SetupDiGetDeviceInstallParamsW(set, d, ref p)) throw WinError.Last("SetupDiGetDeviceInstallParams");
        p.FlagsEx |= DI_FLAGSEX_ALLOWEXCLUDEDDRVS;
        if (path != null)
        {
            if (path.Length >= 260) throw new DeviceException("That folder path is too long for Windows' driver search.", 206);
            for (var i = 0; i < path.Length; i++) p.DriverPath[i] = path[i]; p.DriverPath[path.Length] = '\0';
            if (singleInf) p.Flags |= DI_ENUMSINGLEINF; else if (recursive) p.FlagsEx |= DI_FLAGSEX_RECURSIVESEARCH;
        }
        if (!SetupDiSetDeviceInstallParamsW(set, d, p)) throw WinError.Last("SetupDiSetDeviceInstallParams");
    }

    /// <summary>Drivers for a device: compatible ones, or every driver of its class. Path narrows the search to a folder or one INF.</summary>
    public static List<DriverChoice> Choices(string id, bool compatibleOnly, string? path = null, bool recursive = false)
    {
        using var s = new DevSet(id); var type = compatibleOnly ? SPDIT_COMPATDRIVER : SPDIT_CLASSDRIVER;
        fixed (SP_DEVINFO_DATA* d = &s.Data)
        {
            Search(s.Set, d, path, recursive, path?.EndsWith(".inf", StringComparison.OrdinalIgnoreCase) == true);
            if (!SetupDiBuildDriverInfoList(s.Set, d, type)) throw WinError.Last("SetupDiBuildDriverInfoList");
            try { return Enumerate(s.Set, d, type); } finally { SetupDiDestroyDriverInfoList(s.Set, d, type); }
        }
    }

    /// <summary>Every driver of a class, for hardware Windows can't detect.</summary>
    public static List<DriverChoice> ClassChoices(Guid cls, string? infPath = null)
    {
        var set = SetupDiCreateDeviceInfoList(infPath == null ? &cls : null, 0); if (set == INVALID) throw WinError.Last("SetupDiCreateDeviceInfoList");
        try
        {
            Search(set, null, infPath, false, infPath != null);
            if (!SetupDiBuildDriverInfoList(set, null, SPDIT_CLASSDRIVER)) throw WinError.Last("SetupDiBuildDriverInfoList");
            try { return Enumerate(set, null, SPDIT_CLASSDRIVER); } finally { SetupDiDestroyDriverInfoList(set, null, SPDIT_CLASSDRIVER); }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    /// <summary>Copies a package from a folder into the driver store and returns the published INF path.</summary>
    static string Publish(string inf)
    {
        if (Path.GetDirectoryName(inf)!.Equals(InfFolder, StringComparison.OrdinalIgnoreCase) || inf.Contains(@"\DriverStore\", StringComparison.OrdinalIgnoreCase)) return inf;
        var b = stackalloc char[520];
        return SetupCopyOEMInfW(inf, Path.GetDirectoryName(inf), 1, 0, b, 520, out _, out _) ? new string(b) : throw WinError.Last("SetupCopyOEMInf");
    }

    static bool InstallChoice(nint set, SP_DEVINFO_DATA* d, DriverChoice c, nint hwnd)
    {
        var inf = Publish(c.InfPath); Search(set, d, inf, false, true);
        // Look in the compatible list first; a driver the user forced is only in the class list.
        foreach (var type in new[] { SPDIT_COMPATDRIVER, SPDIT_CLASSDRIVER })
        {
            if (!SetupDiBuildDriverInfoList(set, d, type)) { if (type == SPDIT_CLASSDRIVER) throw WinError.Last("SetupDiBuildDriverInfoList"); continue; }
            var v = NewDrvInfo();
            for (uint i = 0; SetupDiEnumDriverInfoW(set, d, type, i, ref v); i++)
            {
                var t = v; var r = Read(set, d, &t);
                if (r.Description != c.Description || r.Version != c.Version || r.Manufacturer != c.Manufacturer) continue;
                if (!SetupDiSetSelectedDriverW(set, d, &t)) throw WinError.Last("SetupDiSetSelectedDriver");
                return DiInstallDevice(hwnd, set, d, &t, 0, out var reboot) ? reboot : throw WinError.Last("DiInstallDevice");
            }
            SetupDiDestroyDriverInfoList(set, d, type);
        }
        throw new DeviceException("Windows could not find that driver again after adding it, so nothing was changed.", 0x103);
    }

    public static bool Install(string id, DriverChoice c, nint hwnd)
    {
        using var s = new DevSet(id, hwnd); fixed (SP_DEVINFO_DATA* d = &s.Data) return InstallChoice(s.Set, d, c, hwnd);
    }

    /// <summary>Installs the best driver already in the driver store.</summary>
    public static bool InstallBest(string id, nint hwnd)
    {
        using var s = new DevSet(id, hwnd); fixed (SP_DEVINFO_DATA* d = &s.Data) return DiInstallDevice(hwnd, s.Set, d, null, 0, out var r) ? r : throw WinError.Last("DiInstallDevice");
    }

    /// <summary>Creates a device by hand and installs the chosen driver on it, as the Add Hardware wizard does.</summary>
    public static bool AddLegacy(DriverChoice c, nint hwnd)
    {
        var inf = Publish(c.InfPath); var name = stackalloc char[64];
        if (!SetupDiGetINFClassW(inf, out var cls, name, 64, out _)) throw WinError.Last("SetupDiGetINFClass");
        var set = SetupDiCreateDeviceInfoList(&cls, hwnd); if (set == INVALID) throw WinError.Last("SetupDiCreateDeviceInfoList");
        try
        {
            var data = NewDevInfo();
            if (!SetupDiCreateDeviceInfoW(set, new string(name), cls, c.Description, hwnd, 1, ref data)) throw WinError.Last("SetupDiCreateDeviceInfo");
            Search(set, &data, inf, false, true);
            if (!SetupDiBuildDriverInfoList(set, &data, SPDIT_CLASSDRIVER)) throw WinError.Last("SetupDiBuildDriverInfoList");
            var v = NewDrvInfo(); string? hw = null; var found = false;
            for (uint i = 0; !found && SetupDiEnumDriverInfoW(set, &data, SPDIT_CLASSDRIVER, i, ref v); i++)
            {
                var r = Read(set, &data, &v); if (r.Description != c.Description || r.Version != c.Version || r.Manufacturer != c.Manufacturer) continue;
                found = true; SetupDiGetDriverInfoDetailW(set, &data, &v, null, 0, out var need); var b = new byte[Math.Max(need, (uint)sizeof(SP_DRVINFO_DETAIL_DATA))];
                fixed (byte* pb = b)
                {
                    var det = (SP_DRVINFO_DETAIL_DATA*)pb; det->cbSize = (uint)sizeof(SP_DRVINFO_DETAIL_DATA);
                    if (SetupDiGetDriverInfoDetailW(set, &data, &v, det, (uint)b.Length, out _)) { var off = (int)((byte*)det->HardwareID - pb); hw = S(det->HardwareID, (b.Length - off) / 2); }
                }
            }
            if (!found) throw new DeviceException("Windows could not find that driver again after adding it, so nothing was changed.", 0x103);
            if (!string.IsNullOrEmpty(hw))
            {
                var ids = Encoding.Unicode.GetBytes(hw + "\0\0");
                fixed (byte* pi = ids) if (!SetupDiSetDeviceRegistryPropertyW(set, ref data, 1, pi, (uint)ids.Length)) throw WinError.Last("SetupDiSetDeviceRegistryProperty");
            }
            if (!SetupDiCallClassInstaller(DIF_REGISTERDEVICE, set, &data)) throw WinError.Last("DIF_REGISTERDEVICE");
            if (SetupDiSetSelectedDriverW(set, &data, &v) && DiInstallDevice(hwnd, set, &data, &v, 0, out var reboot)) return reboot;
            var err = WinError.Last("DiInstallDevice"); SetupDiCallClassInstaller(DIF_REMOVE, set, &data); throw err; // leave no half-made device behind
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    /// <summary>Goes back to the driver that was replaced. Null when Windows kept no earlier driver.</summary>
    public static bool? Rollback(string id, nint hwnd)
    {
        using var s = new DevSet(id, hwnd);
        fixed (SP_DEVINFO_DATA* d = &s.Data)
        {
            if (DiRollbackDriver(s.Set, d, hwnd, 1, out var r)) return r;
            var e = (uint)Marshal.GetLastPInvokeError(); return e == 0x103 ? null : throw WinError.From(e, "DiRollbackDriver");
        }
    }

    /// <summary>Windows' own Update Driver window, as a second way in.</summary>
    public static bool ShowWindowsWizard(string id, nint hwnd)
    {
        using var s = new DevSet(id, hwnd);
        fixed (SP_DEVINFO_DATA* d = &s.Data)
        {
            if (DiShowUpdateDevice(hwnd, s.Set, d, 0, out var r)) return r;
            var e = (uint)Marshal.GetLastPInvokeError(); return e == 1223 ? false : throw WinError.From(e, "DiShowUpdateDevice"); // 1223: the user closed it
        }
    }

    // ---------- driver files ----------
    public static List<DriverFile> Files(Device dev)
    {
        var paths = new List<string>();
        try { paths = QueueFiles(dev); } catch (DeviceException) { }
        if (paths.Count == 0) paths = ServiceFiles(dev);
        return [.. paths.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).Select(Describe)];
    }

    static DriverFile Describe(string p)
    {
        try { if (File.Exists(p)) { var v = FileVersionInfo.GetVersionInfo(p); return new(p, v.CompanyName?.Trim() is { Length: > 0 } c ? c : "Unknown", v.FileVersion?.Trim() is { Length: > 0 } f ? f : "Not available", v.LegalCopyright?.Trim() is { Length: > 0 } l ? l : "Not available"); } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return new(p, "Not available", "Not available", "Not available");
    }

    /// <summary>Asks the installer which files the installed driver would copy, without copying any.</summary>
    static List<string> QueueFiles(Device dev)
    {
        var res = new List<string>(); if (string.IsNullOrEmpty(dev.Inf)) return res;
        using var s = new DevSet(dev.Id);
        fixed (SP_DEVINFO_DATA* d = &s.Data)
        {
            Search(s.Set, d, Path.Combine(InfFolder, dev.Inf), false, true);
            var p = NewInstallParams(); SetupDiGetDeviceInstallParamsW(s.Set, d, ref p); p.FlagsEx |= DI_FLAGSEX_INSTALLEDDRIVER; if (!SetupDiSetDeviceInstallParamsW(s.Set, d, p)) throw WinError.Last("SetupDiSetDeviceInstallParams");
            if (!SetupDiBuildDriverInfoList(s.Set, d, SPDIT_CLASSDRIVER)) throw WinError.Last("SetupDiBuildDriverInfoList");
            var v = NewDrvInfo(); if (!SetupDiEnumDriverInfoW(s.Set, d, SPDIT_CLASSDRIVER, 0, ref v)) return res;
            if (!SetupDiSetSelectedDriverW(s.Set, d, &v)) throw WinError.Last("SetupDiSetSelectedDriver");
            var q = SetupOpenFileQueue(); if (q == INVALID) throw WinError.Last("SetupOpenFileQueue");
            try
            {
                SetupDiGetDeviceInstallParamsW(s.Set, d, ref p); p.FileQueue = q; p.Flags |= DI_NOVCP | DI_QUIETINSTALL;
                if (!SetupDiSetDeviceInstallParamsW(s.Set, d, p) || !SetupDiCallClassInstaller(DIF_INSTALLDEVICEFILES, s.Set, d)) throw WinError.Last("DIF_INSTALLDEVICEFILES");
                FileCallback cb = (_, n, p1, _) => { if (n == 0xF && Marshal.PtrToStringUni(p1) is { } f) res.Add(f); return 0; };
                SetupScanFileQueueW(q, 4, 0, cb, 0, out _); GC.KeepAlive(cb);
                p.FileQueue = 0; p.Flags &= ~DI_NOVCP; SetupDiSetDeviceInstallParamsW(s.Set, d, p);
            }
            finally { SetupCloseFileQueue(q); }
        }
        return res;
    }

    static List<string> ServiceFiles(Device dev)
    {
        var l = new List<string>(); var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string[] names = [.. Props.Get(dev.DevInst, Keys.Service)?.StrList ?? [], .. Props.Get(dev.DevInst, Keys.UpperFilters)?.StrList ?? [], .. Props.Get(dev.DevInst, Keys.LowerFilters)?.StrList ?? []];
        foreach (var n in names)
        {
            using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + n);
            var path = k?.GetValue("ImagePath") as string ?? $@"System32\drivers\{n}.sys";
            path = path.Replace(@"\??\", "").Trim('"'); if (path.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase)) path = path[12..];
            path = Environment.ExpandEnvironmentVariables(path); if (!Path.IsPathRooted(path)) path = Path.Combine(win, path);
            if (File.Exists(path)) l.Add(path);
        }
        return l;
    }

    // ---------- pages the driver itself adds ----------
    /// <summary>Opens the pages a driver or device class adds (Advanced, Port Settings, Volumes and so on) in a classic Windows property window. False when there are none.</summary>
    public static bool ShowDriverPages(Device dev, nint hwnd)
    {
        using var s = new DevSet(dev.Id, hwnd); const int max = 32; var pages = stackalloc nint[max]; uint need;
        fixed (SP_DEVINFO_DATA* d = &s.Data)
        fixed (char* title = dev.Name + " driver pages")
        {
            var h = new PROPSHEETHEADER { dwSize = (uint)sizeof(PROPSHEETHEADER), hwndParent = hwnd, pszCaption = (nint)title, phpage = pages };
            if (!SetupDiGetClassDevPropertySheetsW(s.Set, d, &h, max, &need, DIGCDP_ADVANCED)) { var e = (uint)Marshal.GetLastPInvokeError(); if (h.nPages == 0) return e is 0 or 0xE0000224 or 0x103 or 122 or 2 ? false : throw WinError.From(e, "SetupDiGetClassDevPropertySheets"); }
            if (h.nPages == 0) return false;
            if (PropertySheetW(&h) == -1) throw WinError.Last("PropertySheet");
            return true;
        }
    }
    const uint DIGCDP_ADVANCED = 2;

    /// <summary>Windows' own page for choosing resource settings by hand.</summary>
    public static bool ShowResourcePage(Device dev, nint hwnd)
    {
        using var s = new DevSet(dev.Id, hwnd); var lib = NativeLibrary.Load("setupapi.dll"); var fn = (delegate* unmanaged<SP_PROPSHEETPAGE_REQUEST*, delegate* unmanaged<nint, nint, int>, nint, int>)NativeLibrary.GetExport(lib, "ExtensionPropSheetPageProc");
        fixed (SP_DEVINFO_DATA* d = &s.Data)
        fixed (char* title = dev.Name + " resources")
        {
            nint page = 0; var rq = new SP_PROPSHEETPAGE_REQUEST { cbSize = (uint)sizeof(SP_PROPSHEETPAGE_REQUEST), PageRequested = 1, DeviceInfoSet = s.Set, DeviceInfoData = d };
            if (fn(&rq, &AddPage, (nint)(&page)) == 0 || page == 0) return false;
            var h = new PROPSHEETHEADER { dwSize = (uint)sizeof(PROPSHEETHEADER), hwndParent = hwnd, pszCaption = (nint)title, nPages = 1, phpage = &page };
            if (PropertySheetW(&h) == -1) throw WinError.Last("PropertySheet");
            return true;
        }
    }
    [UnmanagedCallersOnly] static int AddPage(nint page, nint ctx) { *(nint*)ctx = page; return 1; }
}
