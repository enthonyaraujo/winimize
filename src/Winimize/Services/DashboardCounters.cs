using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
namespace Winimize;

// Keep this sampler separate from the before/after measurements in Meter.
internal sealed class DashboardCounters : IDisposable
{
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhOpenQuery(string? source, UIntPtr user, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhAddEnglishCounter(IntPtr query, string path, UIntPtr user, out IntPtr counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr data);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
    [StructLayout(LayoutKind.Sequential)]
    struct SampleItem { public IntPtr Name; public uint Status; public double Value; }
    IntPtr query, counter;
    bool unavailable;
    long lastTime;
    readonly Dictionary<string, long> bytes = [];
    public double? Gpu { get; private set; }
    public double? Transfer { get; private set; }
    public void Sample()
    {
        try { Gpu = GpuUsage(); }
        catch (Exception) { Gpu = null; unavailable = true; }
        try { Transfer = NetworkRate(); }
        catch (Exception) { Transfer = null; }
    }
    double? NetworkRate()
    {
        var timestamp = Stopwatch.GetTimestamp();
        double delta = 0;
        bool comparable = false;
        var live = new HashSet<string>();
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up ||
               adapter.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            try
            {
                var info = adapter.GetIPStatistics();
                long value = info.BytesReceived + info.BytesSent;
                if (bytes.TryGetValue(adapter.Id, out long last) && value >= last) { delta += value - last; comparable = true; }
                bytes[adapter.Id] = value;
                live.Add(adapter.Id);
            }
            catch (NetworkInformationException) { }
        }
        foreach (var id in bytes.Keys.Where(x => !live.Contains(x)).ToArray()) bytes.Remove(id);
        double dt = (double)(timestamp - lastTime) / Stopwatch.Frequency;
        lastTime = timestamp;
        return comparable && dt > 0 ? delta / dt : null;
    }
    double? GpuUsage()
    {
        if (unavailable) return null;
        if (query == IntPtr.Zero)
        {
            if (PdhOpenQuery(null, 0, out query) != 0 ||
               PdhAddEnglishCounter(query, @"\GPU Engine(*)\Utilization Percentage", 0, out counter) != 0)
            { unavailable = true; return null; }
            PdhCollectQueryData(query);
            return null;
        }
        if (PdhCollectQueryData(query) != 0) return null;
        const uint doubleFormat = 0x200, moreData = 0x800007D2;
        uint size = 0;
        if (PdhGetFormattedCounterArray(counter, doubleFormat, ref size, out _, IntPtr.Zero) != moreData || size is 0 or > 4000000) return null;
        int stride = Marshal.SizeOf<SampleItem>();
        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArray(counter, doubleFormat, ref size, out var count, buffer) != 0 || count > size / stride) return null;
            var sums = new Dictionary<string, double>();
            // Each process contributes to an engine. Report the busiest engine, not the sum of independent engines.
            for (int i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<SampleItem>(buffer + i * stride);
                if (item.Status > 1 || !double.IsFinite(item.Value)) continue;
                string? name = Marshal.PtrToStringUni(item.Name);
                if (name == null) continue;
                int index = name.IndexOf("luid_", StringComparison.OrdinalIgnoreCase);
                if (index < 0) continue;
                string engine = name[index..];
                sums[engine] = sums.GetValueOrDefault(engine) + item.Value;
            }
            return sums.Count > 0 ? Math.Clamp(sums.Values.Max(), 0, 100) : null;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }
    public void Stop()
    {
        if (query != IntPtr.Zero) PdhCloseQuery(query);
        query = counter = IntPtr.Zero;
        bytes.Clear(); lastTime = 0; Gpu = Transfer = null;
    }
    public void Dispose() => Stop();
}
