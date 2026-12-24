namespace ModernDeviceManager.Core;

/// <summary>Looks for a driver on Windows Update through the Windows Update Agent.</summary>
public sealed class OnlineDriver
{
    readonly dynamic _session, _update;
    public string Title { get; } public string Version { get; } public DateTime? Date { get; } public string Eula { get; }
    OnlineDriver(dynamic s, dynamic u)
    {
        _session = s; _update = u; Title = (string)u.Title; Date = u.DriverVerDate as DateTime?; Version = Date?.ToShortDateString() ?? "";
        Eula = (bool)u.EulaAccepted ? "" : (string?)u.EulaText ?? "";
    }

    public static OnlineDriver? Find(string id)
    {
        var dev = Devices.Find(id); if (dev == null) return null;
        var ids = (Props.Get(dev.DevInst, Keys.HardwareIds)?.StrList ?? []).Concat(Props.Get(dev.DevInst, Keys.CompatibleIds)?.StrList ?? []).ToList();
        var have = Props.Get(dev.DevInst, Keys.DriverDate)?.Date;
        dynamic session = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session", true)!)!;
        session.ClientApplicationID = "Modern Device Manager";
        dynamic found = session.CreateUpdateSearcher().Search("IsInstalled=0 and Type='Driver'").Updates;
        OnlineDriver? best = null; var rank = int.MaxValue;
        for (var i = 0; i < (int)found.Count; i++)
        {
            dynamic u = found.Item(i); var hw = (string?)u.DriverHardwareID ?? "";
            var r = ids.FindIndex(x => x.Equals(hw, StringComparison.OrdinalIgnoreCase)); if (r < 0) continue;
            var date = u.DriverVerDate as DateTime?;
            if (have != null && date != null && date.Value.Date <= have.Value.Date && dev.Problem == 0) continue;
            if (r < rank) { rank = r; best = new OnlineDriver(session, u); }
        }
        return best;
    }

    /// <summary>Downloads and installs it. Call only after the user accepted any licence text. True when a restart is needed.</summary>
    public bool Install(bool eulaAccepted)
    {
        if (Eula.Length > 0) { if (!eulaAccepted) throw new DeviceException("The licence was not accepted, so nothing was installed.", 0); _update.AcceptEula(); }
        dynamic list = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.UpdateColl", true)!)!; list.Add(_update);
        dynamic dl = _session.CreateUpdateDownloader(); dl.Updates = list;
        if ((int)dl.Download().ResultCode is not (2 or 3)) throw new DeviceException("Windows Update could not download the driver.", 0);
        dynamic ins = _session.CreateUpdateInstaller(); ins.Updates = list; dynamic res = ins.Install();
        if ((int)res.ResultCode is not (2 or 3)) throw new DeviceException($"Windows Update could not install the driver (0x{(uint)(int)res.HResult:X8}).", (uint)(int)res.HResult);
        return (bool)res.RebootRequired;
    }
}
