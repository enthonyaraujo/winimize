using System.Diagnostics;
using System.Security.Principal;
using System.Xml;
using System.Xml.Linq;

namespace Winimize;

internal record BootCost(string Image, long CpuUs, long Disk)
{
    public int Rank => CpuUs > 1_000_000 || Disk > 3 * 1048576 ? 3 :
        CpuUs >= 300_000 || Disk >= 314573 ? 2 : 1;
    public string Label => Rank switch { 3 => "Alto", 2 => "Médio", _ => "Baixo" };
}
internal sealed record Logon(DateTime? At, BootCost[] Costs, Dictionary<string,long> Resident)
{
    public static readonly Logon Empty = new(null, [], new(StringComparer.OrdinalIgnoreCase));
    internal static BootCost[] Parse(Stream data)
    {
        using var xml = XmlReader.Create(data, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 8_388_608
        });
        var root = XElement.Load(xml);
        if (root.Name != "StartupData") throw new InvalidDataException();
        List<BootCost> rows = [];
        foreach (var e in root.Elements("Process"))
        {
            string? path = (string?)e.Attribute("Name");
            string? parent = Path.GetFileName((string?)e.Element("ParentName"))?.ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(path) || parent is not ("explorer.exe" or "userinit.exe" or "taskhostw.exe")) continue;
            if (long.TryParse((string?)e.Element("CpuUsage"), out var cpu) && cpu >= 0 &&
                long.TryParse((string?)e.Element("DiskUsage"), out var disk) && disk >= 0)
                rows.Add(new(path, cpu, disk));
        }
        return rows.ToArray();
    }
    public BootCost? Match(Launch item, Launch[] all)
    {
        if (item.Path.Length == 0 || all.Count(x => Same(x.Path, item.Path)) != 1) return null;
        var matches = Costs.Where(c => Same(item.Path, c.Image)).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }
    static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    public static Logon Read()
    {
        var resident = new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        using var self = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcesses())
            using (process) try
            {
                if (process.SessionId != self.SessionId || process.MainModule?.FileName is not string path) continue;
                resident[path] = Math.Max(resident.GetValueOrDefault(path), process.WorkingSet64);
            }
            catch (Exception) { /* Process exited or access denied. */ }
        try
        {
            var folder = new DirectoryInfo(Path.Combine(Environment.SystemDirectory, @"wdi\LogFiles\StartupInfo"));
            var prefix = WindowsIdentity.GetCurrent().User!.Value + "_StartupInfo";
            var file = folder.EnumerateFiles(prefix + "*.xml")
                .Where(x => !x.Attributes.HasFlag(FileAttributes.ReparsePoint) && x.Length is > 0 and <= 8388608 &&
                    uint.TryParse(Path.GetFileNameWithoutExtension(x.Name)[prefix.Length..], out _))
                .MaxBy(x => x.LastWriteTimeUtc);
            if (file != null && file.LastWriteTime <= DateTime.Now && file.LastWriteTime >= DateTime.Now.AddDays(-30))
            {
                using var input = file.OpenRead();
                return new(file.LastWriteTime, Parse(input), resident);
            }
        }
        catch (Exception e) when (e is IOException or XmlException or UnauthorizedAccessException or InvalidDataException) { }
        return new(null, [], resident);
    }
}
