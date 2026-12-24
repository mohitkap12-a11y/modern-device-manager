using static ModernDeviceManager.Core.Native;
namespace ModernDeviceManager.Core;

public enum ResKind { Dma, Io, Irq, LargeMemory, Memory, Bus }
public sealed record Resource(ResKind Kind, ulong Start, ulong End, bool Shared, Device? Owner = null)
{
    public static string KindName(ResKind k) => k switch { ResKind.Dma => "Direct memory access (DMA)", ResKind.Io => "Input/output (IO)", ResKind.Irq => "Interrupt request (IRQ)", ResKind.LargeMemory => "Large memory", ResKind.Memory => "Memory", _ => "Bus number" };
    public string Setting => Kind switch
    {
        ResKind.Irq => (int)Start < 0 ? $"0x{(uint)Start:X8} ({(int)Start})" : $"0x{Start:X8} ({Start:D2})", ResKind.Dma => Start.ToString(), ResKind.Bus => Start == End ? $"{Start}" : $"{Start} - {End}",
        ResKind.Io => $"{Start:X4} - {End:X4}", ResKind.LargeMemory => $"{Start:X16} - {End:X16}", _ => $"{Start:X} - {End:X}"
    };
    /// <summary>The text of an entry in the two resource views.</summary>
    public string TreeText => Kind switch
    {
        ResKind.Irq => $"({(Shared ? "PCI" : "ISA")}) {Setting}", ResKind.Dma or ResKind.Bus => Setting, ResKind.Io => $"[{Start:X8} - {End:X8}]", _ => $"[{Start:X16} - {End:X16}]"
    };
    public bool Overlaps(Resource o) => Kind == o.Kind && Start <= o.End && o.Start <= End;
    public bool Contains(Resource o) => Kind == o.Kind && Start <= o.Start && o.End <= End && (End - Start) > (o.End - o.Start);
}

public static unsafe class ResourceReader
{
    /// <summary>What the device is using now, or what the firmware or a forced setting gives it when it is not running.</summary>
    public static (List<Resource> List, bool Allocated) Of(Device d)
    {
        foreach (var lc in d.Present ? new[] { ALLOC_LOG_CONF, FORCED_LOG_CONF, BOOT_LOG_CONF } : [BOOT_LOG_CONF])
        {
            var l = Read(d, lc); if (l.Count > 0) return (l, lc == ALLOC_LOG_CONF);
        }
        return ([], false);
    }

    static List<Resource> Read(Device d, uint type)
    {
        var l = new List<Resource>();
        if (CM_Get_First_Log_Conf(out var lc, d.DevInst, type) != CR_SUCCESS) return l;
        try
        {
            var prev = lc; nint held = 0;
            while (CM_Get_Next_Res_Des(out var rd, prev, 0, out var id, 0) == CR_SUCCESS)
            {
                if (held != 0) CM_Free_Res_Des_Handle(held);
                held = prev = rd;
                if (CM_Get_Res_Des_Data_Size(out var n, rd, 0) != CR_SUCCESS || n == 0) continue;
                var b = new byte[Math.Max(n, 64)];
                fixed (byte* p = b)
                {
                    if (CM_Get_Res_Des_Data(rd, p, n, 0) != CR_SUCCESS) continue;
                    if (Parse(id, p, n) is { } r) l.Add(r with { Owner = d });
                }
            }
            if (held != 0) CM_Free_Res_Des_Handle(held);
        }
        finally { CM_Free_Log_Conf_Handle(lc); }
        return l;
    }

    public static Resource? Parse(uint id, byte* p, uint n) => id switch
    {
        1 when n >= sizeof(MEM_DES) => ((MEM_DES*)p)->End < ((MEM_DES*)p)->Base ? null : new(ResKind.Memory, ((MEM_DES*)p)->Base, ((MEM_DES*)p)->End, false),
        7 when n >= sizeof(MEM_DES) => ((MEM_DES*)p)->End < ((MEM_DES*)p)->Base ? null : new(ResKind.LargeMemory, ((MEM_DES*)p)->Base, ((MEM_DES*)p)->End, false),
        2 when n >= sizeof(IO_DES) => ((IO_DES*)p)->End < ((IO_DES*)p)->Base ? null : new(ResKind.Io, ((IO_DES*)p)->Base, ((IO_DES*)p)->End, false),
        3 when n >= sizeof(DMA_DES) => new(ResKind.Dma, ((DMA_DES*)p)->Chan, ((DMA_DES*)p)->Chan, false),
        4 when n >= sizeof(IRQ_DES) => new(ResKind.Irq, ((IRQ_DES*)p)->Num, ((IRQ_DES*)p)->Num, (((IRQ_DES*)p)->Flags & 1) != 0),
        6 when n >= sizeof(BUS_DES) => new(ResKind.Bus, ((BUS_DES*)p)->Base, ((BUS_DES*)p)->End, false),
        _ => null
    };

    /// <summary>Other present devices that use the same setting without sharing it. A bus passing a range to the devices on it is not a conflict.</summary>
    public static List<(Resource Mine, Device Other)> Conflicts(Device d, List<Resource> mine, List<Device> all)
    {
        var byId = all.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase); var res = new List<(Resource, Device)>();
        bool Above(Device a, Device b) { for (var i = 0; i < 64 && b.ParentId != null && byId.TryGetValue(b.ParentId, out var up); i++) { if (up.Id.Equals(a.Id, StringComparison.OrdinalIgnoreCase)) return true; b = up; } return false; }
        foreach (var o in all.Where(x => x.Present && x.Problem == 0 && !x.Id.Equals(d.Id, StringComparison.OrdinalIgnoreCase)))
        {
            var (theirs, alloc) = Of(o); if (!alloc || theirs.Count == 0 || Above(o, d) || Above(d, o)) continue;
            foreach (var m in mine) if (theirs.Any(t => t.Overlaps(m) && !(t.Shared && m.Shared))) res.Add((m, o));
        }
        return res;
    }
}
