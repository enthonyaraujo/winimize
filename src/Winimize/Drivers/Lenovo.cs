using System.Net.Http;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using System.Xml;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace Winimize;

internal static partial class Vendors
{
    static async Task<XElement> Read(Uri source, CancellationToken cancel, string? sha = null)
    {
        if (source.Scheme != "https" || source.Host != "download.lenovo.com" || source.UserInfo != "" || !source.IsDefaultPort ||
           !Regex.IsMatch(source.PathAndQuery, @"^/(catalog|pccbbs)/[A-Za-z0-9_/-]+\.xml$")) throw new InvalidDataException();
        byte[] xml = await Client.GetByteArrayAsync(source, cancel);
        if (sha != null && !Convert.ToHexString(SHA256.HashData(xml)).Equals(sha, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
        using var reader = XmlReader.Create(new MemoryStream(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XElement.Load(reader);
    }
    // Accept only simple INF detection rules. Never execute commands supplied by a catalog.
    static IEnumerable<Offer> LenovoEntries(XElement root, Uri source, string os, int build)
    {
        var detection = root.Element("DetectInstall")?.Element("_Driver");
        var rules = root.Element("Dependencies")?.Element("And");
        if ((string?)root.Element("DetectVersion")?.Attribute("type") != "Inf" || rules == null || detection == null ||
            (string?)root.Attribute("hide") != "False" || !Version.TryParse((string?)root.Attribute("version"), out var version) ||
            detection.Element("Version")?.Value != version + "^") yield break;
        foreach (var id in detection.Elements("HardwareID").Select(e => e.Value))
        {
            if (id == null || !id.Contains("SUBSYS_") || !root.Element("DetectVersion")!.Elements("_PnPID").Any(x => x.Value == id)) continue;
            bool Valid(XElement node) => node.Name.LocalName switch
            {
                "And" => node.HasElements && node.Elements().All(Valid),
                "Or" => node.Elements().Any(Valid),
                "_PnPID" => node.Value == id,
                "_Bios" => node.Elements("Level").Any(e => e.Value == "*"),
                "_OS" => node.Elements("OS").Any(e => e.Value == os),
                "_CPUAddressWidth" => node.Element("AddressWidth")?.Value == "64",
                "_WindowsBuildVersion" => node.Element("Version")?.Value is string s && s.EndsWith('^') && int.TryParse(s[..^1], out int min) && build >= min,
                _ => false
            };
            if (Valid(rules)) yield return new(id, version, source);
        }
    }
    static async Task<List<Offer>> Lenovo(Computer pc, CancellationToken token)
    {
        List<Offer> result = [];
        if (!Match(pc.ComputerMaker, "LENOVO") || !Regex.IsMatch(pc.Model, "^[A-Za-z0-9]{4}") || RuntimeInformation.OSArchitecture != Architecture.X64) return result;
        int build = Environment.OSVersion.Version.Build;
        var os = build >= 22000 ? "win11" : "win10";

        var index = await Read(new Uri($"https://download.lenovo.com/catalog/{pc.Model[..4].ToLowerInvariant()}_{os}.xml"), token);
        int failures = 0;
        await Parallel.ForEachAsync(index.Elements("package").Where(p => p.Element("category")?.Value is string name && !Regex.IsMatch(name, "BIOS|Firmware|Software|Utility", RegexOptions.IgnoreCase)).Take(70),
            new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = token }, async (p, t) =>
            {
                if (p.Element("checksum") is not XElement sum || (string?)sum.Attribute("type") != "sha256") return;
                var uri = new Uri(p.Element("location")!.Value);
                try
                {
                    var root = await Read(uri, t, sum.Value);
                    var items = LenovoEntries(root, uri, os.ToUpperInvariant(), build);
                    lock (result) result.AddRange(items);
                }
                catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or XmlException or OperationCanceledException) { Interlocked.Increment(ref failures); }
            });
        if (failures > 0 && result.Count == 0) throw new InvalidDataException();
        return result;
    }
}
