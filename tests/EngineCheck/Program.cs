using System.Runtime.CompilerServices; using ModernDeviceManager.Core; using static ModernDeviceManager.Core.Native;
// Checks the non-visual half of the app: struct sizes, tree building on made-up devices, then a read-only walk of the real machine.
var fails = 0; void T(string n, bool ok, object? got = null) { Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {n}{(ok ? "" : $"  got: {got}")}"); if (!ok) fails++; }
unsafe
{
    // Sizes a 64-bit C compiler gives for the SDK headers.
    T("SP_DEVINFO_DATA 32", sizeof(SP_DEVINFO_DATA) == 32, sizeof(SP_DEVINFO_DATA)); T("SP_DEVINSTALL_PARAMS_W 584", sizeof(SP_DEVINSTALL_PARAMS) == 584, sizeof(SP_DEVINSTALL_PARAMS));
    T("SP_PROPCHANGE_PARAMS 20", sizeof(SP_PROPCHANGE_PARAMS) == 20, sizeof(SP_PROPCHANGE_PARAMS)); T("SP_DRVINFO_DATA_V2_W 1568", sizeof(SP_DRVINFO_DATA) == 1568, sizeof(SP_DRVINFO_DATA));
    T("SP_DRVINFO_DETAIL_DATA_W 1584", sizeof(SP_DRVINFO_DETAIL_DATA) == 1584, sizeof(SP_DRVINFO_DETAIL_DATA)); T("SP_DRVINSTALL_PARAMS 32", sizeof(SP_DRVINSTALL_PARAMS) == 32, sizeof(SP_DRVINSTALL_PARAMS));
    T("SP_INF_SIGNER_INFO_V2_W 1568", sizeof(SP_INF_SIGNER_INFO) == 1568, sizeof(SP_INF_SIGNER_INFO)); T("PROPSHEETHEADERW 96", sizeof(PROPSHEETHEADER) == 96, sizeof(PROPSHEETHEADER));
    T("MEM_DES 32", sizeof(MEM_DES) == 32, sizeof(MEM_DES)); T("IO_DES 28", sizeof(IO_DES) == 28, sizeof(IO_DES)); T("DMA_DES 16", sizeof(DMA_DES) == 16); T("IRQ_DES_64 24", sizeof(IRQ_DES) == 24, sizeof(IRQ_DES)); T("BUSNUMBER_DES 20", sizeof(BUS_DES) == 20);
    T("DEVPROPERTY 48", sizeof(DEVPROPERTY) == 48, sizeof(DEVPROPERTY)); T("DEVPROPKEY 20", sizeof(DEVPROPKEY) == 20); T("SP_CLASSIMAGELIST_DATA 24", sizeof(SP_CLASSIMAGELIST_DATA) == 24); T("SP_PROPSHEETPAGE_REQUEST 24", sizeof(SP_PROPSHEETPAGE_REQUEST) == 24);
    var irq = new IRQ_DES { Flags = 1, Num = unchecked((uint)-2) }; T("IRQ text", ResourceReader.Parse(4, (byte*)&irq, 24)?.TreeText == "(PCI) 0xFFFFFFFE (-2)", ResourceReader.Parse(4, (byte*)&irq, 24)?.TreeText);
}
Guid disk = Guid.NewGuid(), sys = Guid.NewGuid(), c1 = Guid.NewGuid();
Device D(string id, string name, Guid cls, string cn, string? parent, uint prob = 0, bool present = true, bool hid = false, string? inf = null, Guid? cont = null) => new() { DevInst = 0, Id = id, Name = name, ClassGuid = cls, ClassName = cn, ParentId = parent, Problem = present ? prob : 45, Present = present, Hidden = hid, Inf = inf, Container = cont ?? Views.ThisComputer, Status = DN_DISABLEABLE };
List<Device> fake = [D("ACPI\\ROOT", "Zed PC", sys, "System devices", "HTREE\\ROOT\\0"), D("PCI\\0", "Root complex", sys, "System devices", "acpi\\root", hid: true), D("PCI\\1", "NVMe", disk, "Disk drives", "PCI\\0", inf: "oem1.inf", cont: c1), D("PCI\\2", "Broken", Guid.Empty, "Other devices", "PCI\\0", 28), D("USB\\9", "Old stick", disk, "Disk drives", "PCI\\0", present: false), D("PCI\\3", "Off", sys, "System devices", "PCI\\0", 22)];
string Dump(Item i, int n = 0) => new string(' ', n) + i.Text + (i.Badge != Badge.None ? "!" + i.Badge : "") + (i.Dim ? "~" : "") + "\n" + string.Concat(i.Children.Select(c => Dump(c, n + 1)));
var pk = new List<DriverPackage> { new("oem1.inf", "nvme.inf", disk, "Acme", "1.2", null), new("oem2.inf", "idle.inf", sys, "Acme", "2", null) };
Func<Guid, string> cnm = g => g == disk ? "Disk drives" : "System devices";
var t = Views.Build(ViewMode.DevicesByType, fake, false, "PC"); T("by type", Dump(t) == "PC\n Disk drives\n  NVMe\n Other devices\n  Broken!Problem\n System devices\n  Off!Disabled\n  Zed PC\n", Dump(t)); T("problem group open, others shut", t.Children.Select(c => c.Expand).SequenceEqual([false, true, true]));
T("by type + hidden", Dump(Views.Build(ViewMode.DevicesByType, fake, true, "PC")).Contains("  Old stick~\n")); 
T("by connection keeps hidden bridge", Dump(Views.Build(ViewMode.DevicesByConnection, fake, false, "PC")) == "PC\n Zed PC\n  Root complex\n   Broken!Problem\n   NVMe\n   Off!Disabled\n", Dump(Views.Build(ViewMode.DevicesByConnection, fake, false, "PC")));
T("by container", Dump(Views.Build(ViewMode.DevicesByContainer, fake, false, "PC", containerName: g => "Fast SSD")).Contains(" Fast SSD\n  NVMe\n"));
T("by driver", Dump(Views.Build(ViewMode.DevicesByDriver, fake, false, "PC", () => pk)) == "PC\n nvme.inf (oem1.inf, Acme)\n  NVMe\n idle.inf (oem2.inf, Acme)\n");
T("drivers by type", Dump(Views.Build(ViewMode.DriversByType, fake, false, "PC", () => pk, className: cnm)) == "PC\n Disk drives\n  nvme.inf (oem1.inf, Acme)\n System devices\n  idle.inf (oem2.inf, Acme)\n");
T("drivers by device", Dump(Views.Build(ViewMode.DriversByDevice, fake, false, "PC", () => pk)) == "PC\n NVMe\n  nvme.inf (oem1.inf, Acme)\n");
List<Resource> R(Device d) => d.Id switch { "PCI\\0" => [new(ResKind.Memory, 0x1000, 0x8FFF, false, d)], "PCI\\1" => [new(ResKind.Memory, 0x2000, 0x2FFF, false, d), new(ResKind.Irq, 0xFFFFFFFE, 0xFFFFFFFE, true, d)], _ => [] };
T("resources by connection", Dump(Views.Build(ViewMode.ResourcesByConnection, fake, false, "PC", resources: R)).Contains(" Memory\n  [0000000000001000 - 0000000000008FFF]  Root complex\n   [0000000000002000 - 0000000000002FFF]  NVMe\n"), Dump(Views.Build(ViewMode.ResourcesByConnection, fake, false, "PC", resources: R)));
T("resources by type is flat", Dump(Views.Build(ViewMode.ResourcesByType, fake, false, "PC", resources: R)).Contains(" Memory\n  [0000000000001000 - 0000000000008FFF]  Root complex\n  [0000000000002000"));
T("keys unique", Enum.GetValues<ViewMode>().All(m => { var w = Views.Build(m, fake, true, "PC", () => pk, R, _ => null, cnm).Walk().Select(x => x.Key).ToList(); return w.Distinct().Count() == w.Count; }));
var hit = Search.Filter(Views.Build(ViewMode.DevicesByType, fake, false, "PC"), "ven_9", d => d.Name == "NVMe" ? ["PCI\\VEN_99"] : []); T("search by hardware id", Dump(hit) == "PC\n Disk drives\n  NVMe\n", Dump(hit)); T("search without a match", Search.Filter(hit, "zzz", _ => []).Children.Count == 0);
T("string list", new PropValue(0x2012, System.Text.Encoding.Unicode.GetBytes("a\0b\0\0")).Lines(Keys.HardwareIds).SequenceEqual(["a", "b"])); T("bool", new PropValue(0x11, [0xFF]).Lines(default)[0] == "TRUE");
T("capabilities", new PropValue(7, [0x84, 0, 0, 0]).Lines(Keys.Capabilities).SequenceEqual(["00000084", "CM_DEVCAP_REMOVABLE", "CM_DEVCAP_SURPRISEREMOVALOK"])); T("event query is XML", System.Xml.Linq.XDocument.Parse(Events.Query("PCI\\VEN_1&DEV_2\\3")) != null);
Console.WriteLine($"-- machine ({Environment.OSVersion}), admin {Devices.IsAdmin}");
void Step(string n, Func<string> f) { try { Console.WriteLine($"OK   {n}: {f()}"); } catch (Exception e) { Console.WriteLine($"ERR  {n}: {e.GetType().Name} {e.Message}"); if (e is not DeviceException) Console.WriteLine(e.StackTrace); } }
var all = new List<Device>();
Step("list", () => { all = Devices.List(); return $"{all.Count} devices, {all.Count(d => d.Present)} present"; });
foreach (var m in Enum.GetValues<ViewMode>()) Step(Views.Name(m), () => { var r = Views.Build(m, all, true, Environment.MachineName, () => Drivers.Packages(all.Select(d => d.Inf!).Where(x => x != null), false), d => ResourceReader.Of(d).List, Props.ContainerName); return $"{r.Children.Count} groups, {r.Walk().Count()} rows"; });
if (args.Contains("-v")) { Console.WriteLine(Dump(Views.Build(ViewMode.DevicesByType, all, true, Environment.MachineName))); Console.WriteLine(Dump(Views.Build(ViewMode.DevicesByConnection, all, true, Environment.MachineName))); }
Step("classes", () => Devices.Classes().Count.ToString());
foreach (var d in all.Where(d => d.Present).OrderByDescending(d => d.Problem != 0).ThenBy(d => d.Inf == null).Take(args.Contains("-v") ? 7 : 2))
{
    Step($"properties of {d.Name}", () => string.Join("; ", Props.All(d.DevInst).Take(8).Select(p => $"{p.Name}={string.Join('|', p.Value.Lines(p.Key))}"))); Step("status", () => Devices.StatusText(d));
    Step("resources", () => string.Join("; ", ResourceReader.Of(d).List.Select(r => r.TreeText))); Step("files", () => string.Join("; ", Drivers.Files(d).Select(f => f.Path))); Step("choices", () => string.Join("; ", Drivers.Choices(d.Id, true).Select(c => $"{c.Text} {c.Provider} {c.InfPath} installed={c.Installed} signed={c.Signed}"))); Step("signer", () => Drivers.Signer(d.Inf));
    Step("events", () => Events.Of(d).Count.ToString()); Step("power", () => { var p = PowerSettings.Read(d.Id); return $"{p.AllowOff} {p.Wake} {p.MagicOnly}"; });
}
Console.WriteLine($"{fails} failed"); return fails;
