using System.Diagnostics.Eventing.Reader;
namespace ModernDeviceManager.Core;

public sealed record DeviceEvent(DateTime Time, string Title, string Text) { public override string ToString() => $"{Title}, {Time:g}"; }

public static class Events
{
    // The log Plug and Play writes device installation and start events to, plus driver install records in the System log.
    const string Pnp = "Microsoft-Windows-Kernel-PnP/Configuration";

    /// <summary>A structured query for one device's events.</summary>
    public static string Query(string id)
    {
        // An XPath 1.0 literal can't escape quotes; device ids hold neither kind in practice.
        var v = id.Contains('\'') ? $"\"{id}\"" : $"'{id}'"; v = System.Security.SecurityElement.Escape(v)!;
        return $"<QueryList><Query Id=\"0\" Path=\"{Pnp}\"><Select Path=\"{Pnp}\">*[EventData[Data[@Name='DeviceInstanceId']={v}]]</Select>"
             + $"<Select Path=\"System\">*[System[Provider[@Name='Microsoft-Windows-UserPnp']]] and *[UserData/*/DeviceInstanceID={v}]</Select></Query></QueryList>";
    }

    public static List<DeviceEvent> Of(Core.Device d, int max = 200)
    {
        var l = new List<DeviceEvent>();
        try
        {
            using var r = new EventLogReader(new EventLogQuery(null, PathType.LogName, Query(d.Id)) { ReverseDirection = true, TolerateQueryErrors = true });
            for (var e = r.ReadEvent(); e != null && l.Count < max; e = r.ReadEvent()) using (e)
            {
                string? text = null; try { text = e.FormatDescription(); } catch (EventLogException) { }
                l.Add(new(e.TimeCreated ?? default, Title(e.Id), text ?? $"Event {e.Id}"));
            }
        }
        catch (EventLogNotFoundException) { }
        return l;
    }

    static string Title(int id) => id switch
    {
        400 => "Device configured", 401 => "Device not configured", 403 => "Driver service added", 410 => "Device started", 411 => "Device not started", 420 => "Device deleted", 421 => "Device could not be deleted", 430 => "Device needs further installation",
        440 => "Device settings migrated", 441 => "Device settings not migrated", 442 => "Device not migrated", 20001 => "Driver management concluded", 20003 => "Driver service added", _ => $"Event {id}"
    };

    /// <summary>Opens Event Viewer on this device's events.</summary>
    public static void OpenViewer(string id)
    {
        var f = Path.Combine(Path.GetTempPath(), "modern-device-manager-events.xml");
        File.WriteAllText(f, $"<ViewerConfig><QueryConfig><QueryParams><UserQuery /></QueryParams><QueryNode><Name>Device events</Name><Description>{System.Security.SecurityElement.Escape(id)}</Description>{Query(id)}</QueryNode></QueryConfig></ViewerConfig>");
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("eventvwr.exe", $"/v:\"{f}\"") { UseShellExecute = true });
    }
}
