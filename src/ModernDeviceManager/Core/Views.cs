namespace ModernDeviceManager.Core;

public enum ViewMode { DevicesByType, DevicesByConnection, DevicesByContainer, DevicesByDriver, DriversByType, DriversByDevice, ResourcesByType, ResourcesByConnection }
public enum Badge { None, Disabled, Problem }

/// <summary>One row of the tree.</summary>
public sealed class Item
{
    public required string Key; public required string Text { get; init; }
    public Device? Device; public DriverPackage? Driver; public Guid? Class; public bool IsRoot, IsFolder;
    /// <summary>The class whose icon to show when there is no device.</summary>
    public Guid IconClass; public string? Glyph;
    public List<Item> Children { get; } = [];
    public override string ToString() => Text;
    public bool Expand, Dim; public Badge Badge;
    public override string ToString() => Text;
    public IEnumerable<Item> Walk() => Children.SelectMany(c => c.Walk()).Prepend(this);
}

public static class Views
{
    static readonly StringComparer Cmp = StringComparer.CurrentCultureIgnoreCase, Id = StringComparer.OrdinalIgnoreCase;
    public static readonly Guid ThisComputer = new("00000000-0000-0000-ffff-ffffffffffff");

    public static string Name(ViewMode m) => m switch
    {
        ViewMode.DevicesByType => "Devices by type", ViewMode.DevicesByConnection => "Devices by connection", ViewMode.DevicesByContainer => "Devices by container", ViewMode.DevicesByDriver => "Devices by driver",
        ViewMode.DriversByType => "Drivers by type", ViewMode.DriversByDevice => "Drivers by device", ViewMode.ResourcesByType => "Resources by type", _ => "Resources by connection"
    };

    static Item For(Device d, string prefix) => new()
    {
        Key = prefix + d.Id, Text = d.Name, Device = d, IconClass = d.ClassGuid, Dim = !d.Present,
        Badge = !d.Present ? Badge.None : d.Disabled ? Badge.Disabled : d.HasProblem ? Badge.Problem : Badge.None
    };
    static bool Trouble(Device d) => d.Present && d.Problem != 0;

    public static Item Build(ViewMode mode, List<Device> all, bool showHidden, string computer, Func<List<DriverPackage>>? packages = null, Func<Device, List<Resource>>? resources = null, Func<Guid, string?>? containerName = null, Func<Guid, string>? className = null)
    {
        var root = new Item { Key = "root", Text = computer, IsRoot = true, Expand = true, IconClass = Devices.ComputerClass };
        var shown = all.Where(d => showHidden || !d.IsHidden).ToList(); className ??= Devices.ClassName;
        switch (mode)
        {
            case ViewMode.DevicesByType: root.Children.AddRange(ByType(shown)); break;
            case ViewMode.DevicesByConnection: Connection(root, all, showHidden); break;
            case ViewMode.DevicesByContainer: root.Children.AddRange(Containers(shown, containerName ?? (_ => null))); break;
            case ViewMode.DevicesByDriver: root.Children.AddRange(ByDriver(shown, packages!())); break;
            case ViewMode.DriversByType:
                foreach (var g in packages!().GroupBy(p => p.ClassGuid).Select(g => (Id: g.Key, Name: className(g.Key), List: g)).OrderBy(g => g.Name, Cmp))
                {
                    var f = new Item { Key = "class:" + g.Id, Text = g.Name, Class = g.Id, IconClass = g.Id, IsFolder = true };
                    f.Children.AddRange(g.List.Select(p => DriverItem(p, f.Key))); root.Children.Add(f);
                }
                break;
            case ViewMode.DriversByDevice:
                var byInf = packages!().ToDictionary(p => p.Inf, Id);
                foreach (var d in shown.Where(d => d.Inf != null && byInf.ContainsKey(d.Inf)).OrderBy(d => d.Name, Cmp)) { var it = For(d, "dev:"); it.Children.Add(DriverItem(byInf[d.Inf!], it.Key)); root.Children.Add(it); }
                break;
            case ViewMode.ResourcesByType: case ViewMode.ResourcesByConnection: ResourceTree(root, all.Where(d => d.Present).ToList(), resources!, mode == ViewMode.ResourcesByConnection); break;
        }
        // Like Device Manager, open the path to anything that has a problem.
        if (mode is ViewMode.DevicesByType or ViewMode.DevicesByConnection or ViewMode.DevicesByContainer) OpenTrouble(root);
        return root;
    }

    static bool OpenTrouble(Item i)
    {
        var any = false; foreach (var c in i.Children) any |= OpenTrouble(c);
        if (any) i.Expand = true;
        return any || i.Device != null && Trouble(i.Device);
    }

    static Item DriverItem(DriverPackage p, string prefix) => new() { Key = $"{prefix}/drv:{p.Inf}", Text = p.Text, Driver = p, IconClass = p.ClassGuid };

    static IEnumerable<Item> ByType(List<Device> shown)
    {
        // Devices with no class of their own share the "Other devices" group.
        foreach (var g in shown.GroupBy(d => d.ClassGuid == Guid.Empty ? Devices.UnknownClass : d.ClassGuid).OrderBy(g => g.First().ClassName, Cmp))
        {
            var f = new Item { Key = "class:" + g.Key, Text = g.First().ClassName, Class = g.Key, IconClass = g.Key, IsFolder = true };
            f.Children.AddRange(g.OrderBy(d => d.Name, Cmp).ThenBy(d => d.Id, Id).Select(d => For(d, "dev:"))); yield return f;
        }
    }

    static void Connection(Item root, List<Device> all, bool showHidden)
    {
        var known = all.ToDictionary(d => d.Id, Id);
        var kids = all.ToLookup(d => d.ParentId != null && known.ContainsKey(d.ParentId) ? d.ParentId : "", Id);
        var seen = new HashSet<string>(Id);
        // A hidden device still shows when something visible hangs off it, or the branch would vanish.
        List<Item> Under(string id)
        {
            var l = new List<Item>();
            foreach (var d in kids[id].OrderBy(d => d.Name, Cmp).ThenBy(d => d.Id, Id))
            {
                if (!seen.Add(d.Id)) continue;
                var it = For(d, "dev:"); it.Children.AddRange(Under(d.Id));
                if (showHidden || !d.IsHidden || it.Children.Count > 0) l.Add(it);
            }
            return l;
        }
        root.Children.AddRange(Under(""));
    }

    static IEnumerable<Item> Containers(List<Device> shown, Func<Guid, string?> name)
    {
        var l = new List<Item>();
        foreach (var g in shown.GroupBy(d => d.Container))
        {
            var ids = g.Select(d => d.Id).ToHashSet(Id); var top = g.FirstOrDefault(d => d.ParentId == null || !ids.Contains(d.ParentId)) ?? g.First();
            var text = g.Key == ThisComputer ? Environment.MachineName : g.Key == Guid.Empty ? "No container" : name(g.Key) ?? top.Name;
            var f = new Item { Key = "container:" + g.Key, Text = text, IsFolder = true, IconClass = g.Key == ThisComputer ? Devices.ComputerClass : top.ClassGuid, Dim = g.All(d => !d.Present) };
            f.Children.AddRange(g.OrderBy(d => d.Name, Cmp).Select(d => For(d, "dev:"))); l.Add(f);
        }
        return l.OrderBy(i => i.Text, Cmp);
    }

    static IEnumerable<Item> ByDriver(List<Device> shown, List<DriverPackage> packages)
    {
        var by = shown.Where(d => d.Inf != null).ToLookup(d => d.Inf!, Id);
        foreach (var p in packages)
        {
            var it = DriverItem(p, ""); it.Children.AddRange(by[p.Inf].OrderBy(d => d.Name, Cmp).Select(d => For(d, it.Key + "/dev:"))); yield return it;
        }
    }

    static void ResourceTree(Item root, List<Device> present, Func<Device, List<Resource>> get, bool nested)
    {
        var parent = present.ToDictionary(d => d.Id, d => d.ParentId, Id);
        var depth = new Dictionary<string, int>(Id);
        int Depth(string id) { if (depth.TryGetValue(id, out var v)) return v; depth[id] = 0; return depth[id] = parent.TryGetValue(id, out var p) && p != null && parent.ContainsKey(p) ? Depth(p) + 1 : 0; }
        bool Above(string a, string b) { for (var i = 0; i < 64 && parent.TryGetValue(b, out var p) && p != null; i++) { if (Id.Equals(p, a)) return true; b = p; } return false; }
        var all = present.SelectMany(get).ToList();
        foreach (var k in new[] { ResKind.Dma, ResKind.Io, ResKind.Irq, ResKind.LargeMemory, ResKind.Memory })
        {
            var mine = all.Where(r => r.Kind == k).OrderBy(r => r.Kind == ResKind.Irq ? (ulong)(uint)r.Start : r.Start).ThenByDescending(r => r.End).ToList(); if (mine.Count == 0) continue;
            var f = new Item { Key = "res:" + k, Text = Resource.KindName(k), IsFolder = true, IconClass = Devices.ComputerClass, Glyph = "\uE950" };
            var placed = new List<(Resource R, Item I)>(); var n = 0;
            foreach (var r in mine.OrderBy(r => nested ? Depth(r.Owner!.Id) : 0))
            {
                var it = For(r.Owner!, $"res:{k}:{r.Start:x}:{n++}:"); it = new Item { Key = it.Key, Text = $"{r.TreeText}  {it.Text}", Device = it.Device, IconClass = it.IconClass, Badge = it.Badge };
                // By connection, a range sits under the bridge or bus that hands it down.
                var up = nested ? placed.Where(p => Above(p.R.Owner!.Id, r.Owner!.Id) && p.R.Start <= r.Start && r.End <= p.R.End).OrderByDescending(p => Depth(p.R.Owner!.Id)).Select(p => p.I).FirstOrDefault() : null;
                (up ?? f).Children.Add(it); placed.Add((r, it));
            }
            root.Children.Add(f);
        }
    }
}

public static class Search
{
    /// <summary>Keeps the rows that match, with the groups above them and everything under them, all opened.</summary>
    public static Item Filter(Item root, string text, Func<Device, IEnumerable<string>> more)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries); if (words.Length == 0) return root;
        bool Has(string s) => words.All(w => s.Contains(w, StringComparison.CurrentCultureIgnoreCase));
        bool Match(Item i) => Has(i.Text) || i.Device is { } d && (Has(d.Id) || Has(d.ClassName) || (d.Inf != null && Has(d.Inf)) || more(d).Any(Has));
        Item? Keep(Item i)
        {
            var self = !i.IsRoot && Match(i); var kids = self ? i.Children : [.. i.Children.Select(Keep).OfType<Item>()];
            if (!self && kids.Count == 0 && !i.IsRoot) return null;
            var c = new Item { Key = i.Key, Text = i.Text, Device = i.Device, Driver = i.Driver, Class = i.Class, IsRoot = i.IsRoot, IsFolder = i.IsFolder, IconClass = i.IconClass, Glyph = i.Glyph, Dim = i.Dim, Badge = i.Badge, Expand = true };
            c.Children.AddRange(kids); return c;
        }
        return Keep(root)!;
    }
}
