using System.Runtime.InteropServices;

namespace Winimize;

internal record Hardware(string Cpu, string Ram, string Gpu, string Disk, string Details,string Model="",string Windows="",int? Apps=null,int? Services=null);
internal record Reading(DateTime Time, double? Cpu, double Total, double Used, int Processes, int? Services = null);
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
    public static async Task<Reading> Sample()
    {
        var meter = new Meter();
        meter.Read();
        List<Reading> samples = [];
        for (int n = 0; n < 10; n++) { await Task.Delay(1000); samples.Add(meter.Read()); }
        int? services = null;
        try { services = int.Parse(await Scripts.Run("ServicesCount")); } catch { }
        return samples.Last() with
        {
            Cpu = samples.Average(x => x.Cpu),
            Used = samples.Average(x => x.Used),
            Processes = (int)Math.Round(samples.Average(x => x.Processes)),
            Services = services
        };
    }
}
