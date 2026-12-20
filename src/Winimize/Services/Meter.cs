using System.Runtime.InteropServices;

namespace Winimize;

internal record Hardware(string Cpu, string Ram, string Gpu, string Disk, string Details,string Model="",string Windows="",int? Apps=null,int? Services=null);
internal record SystemState(int? Services, double? BootSeconds, bool? Defender, bool? Firewall);
internal record Summary(int Count, double Median, double Min, double Max)
{
    public static Summary? From(IEnumerable<double?> input)
    {
        var a = input.OfType<double>().Where(double.IsFinite).Order().ToArray();
        return a.Length == 0 ? null : new(a.Length, (a[(a.Length - 1) / 2] + a[a.Length / 2]) / 2, a[0], a[^1]);
    }
}
internal record Reading(DateTime Time, double? Cpu, double Total, double Used, int Processes, int? Services = null, Summary? CpuWindow = null, Summary? RamWindow = null,
    double? CollectorMiB = null, bool? Interactive = null, SystemState? State = null, bool Stable = false);
internal sealed class Meter
{
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory memory);
    [DllImport("kernel32.dll")] static extern bool K32EnumProcesses([Out] uint[] ids, int length, out int bytes);
    uint[] ids = new uint[1024];
    [StructLayout(LayoutKind.Sequential)]
    struct Memory { public uint Length, Load; public ulong Total, Free, Page, PageFree, Virtual, VirtualFree, Extended; }
    ulong lastIdle, lastTime;
    public Reading Read()
    {
        double? cpu = null;
        if (GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
        {
            ulong time = kernel + user;
            if (lastTime > 0 && time > lastTime && idle >= lastIdle)
                cpu = Math.Clamp(100 * (1d - (double)(idle - lastIdle) / (time - lastTime)), 0, 100);
            lastIdle = idle; lastTime = time;
        }
        Memory m = new() { Length = (uint)Marshal.SizeOf<Memory>() };
        if (!GlobalMemoryStatusEx(ref m)) throw new IOException("Leitura da RAM indisponível.");
        int bytes;
        while (true)
        {
            if (!K32EnumProcesses(ids, ids.Length * sizeof(uint), out bytes)) throw new IOException("Contagem de processos indisponível.");
            if (bytes < ids.Length * sizeof(uint)) break;
            Array.Resize(ref ids, ids.Length * 2);
        }
        return new(DateTime.Now, cpu, m.Total / 1073741824d, (m.Total - m.Free) / 1073741824d, bytes / sizeof(uint));
    }
    public static async Task<Reading> Sample(bool interactive = true)
    {
        var meter = new Meter();
        meter.Read();
        List<Reading> samples = [];
        // Both collectors use the same warm-up and bounded stability check.
        for (int n = 0; n < 20; n++)
        {
            await Task.Delay(1000).ConfigureAwait(false);
            samples.Add(meter.Read());
            if (samples.Count >= 10 && Stable(samples.TakeLast(10))) break;
        }
        samples = samples.TakeLast(10).ToList();
        using var self = System.Diagnostics.Process.GetCurrentProcess();
        var cost = self.WorkingSet64 / 1048576d;
        SystemState? state = null;
        try { state = await Scripts.Query<SystemState>("ServicesCount").ConfigureAwait(false); } catch { }
        return samples.Last() with
        {
            Cpu = samples.Average(x => x.Cpu), CpuWindow = Summary.From(samples.Select(x => x.Cpu)),
            Used = samples.Average(x => x.Used), RamWindow = Summary.From(samples.Select(x => (double?)x.Used)),
            Processes = (int)Math.Round(samples.Average(x => x.Processes)),
            Services = state?.Services, State = state, Interactive = interactive, CollectorMiB = cost,
            Stable = Stable(samples)
        };
    }
    internal static bool Stable(IEnumerable<Reading> points)
    {
        var a = points.ToArray();
        return a.Length >= 10 && a.All(s => s.Cpu is >= 0 and < 35) &&
            a.Max(s => s.Cpu) - a.Min(s => s.Cpu) < 15 && a.Max(s => s.Used) - a.Min(s => s.Used) < .25;
    }
}
