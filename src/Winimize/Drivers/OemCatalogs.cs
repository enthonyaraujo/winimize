using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Winimize;

internal static partial class Vendors
{
    // Dell and HP distribute metadata as a single XML in a cabinet. Never open a driver package.
    static async Task<XElement> Cabinet(Uri uri, CancellationToken token, string? digest = null)
    {
        if (uri.Host is not ("downloads.dell.com" or "hpia.hpcloud.hp.com") ||
           !Regex.IsMatch(uri.AbsolutePath, @"^/[A-Za-z0-9_/.-]+\.cab$")) throw new InvalidDataException();
        var bytes = await Fetch(uri, token);
        if (digest != null && !string.Equals(digest, Convert.ToHexString(SHA256.HashData(bytes)), StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
        if (bytes.Length < 54 || !bytes.AsSpan(0, 4).SequenceEqual("MSCF"u8) || BitConverter.ToUInt16(bytes, 28) != 1 ||
           (BitConverter.ToUInt16(bytes, 30) & 3) != 0) throw new InvalidDataException();
        var offset = BitConverter.ToUInt32(bytes, 16);
        if (offset > bytes.Length - 17) throw new InvalidDataException();
        var size = BitConverter.ToUInt32(bytes, (int)offset);
        var start = (int)offset + 16;
        int end = Array.IndexOf(bytes, (byte)0, start);
        if (size is 0 or > 24_000_000 || end < start || end - start > 150) throw new InvalidDataException();
        var file = Encoding.ASCII.GetString(bytes, start, end - start);
        if (!Regex.IsMatch(file, @"^[A-Za-z0-9_ .-]+\.xml$", RegexOptions.IgnoreCase)) throw new InvalidDataException();
        var dir = Directory.CreateTempSubdirectory("WinOpt-meta-");
        var source = Path.Combine(dir.FullName, "index.cab");
        var target = Path.Combine(dir.FullName, "index.xml");
        try
        {
            await File.WriteAllBytesAsync(source, bytes, token);
            var command = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "expand.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = dir.FullName
            };
            command.ArgumentList.Add(source);
            command.ArgumentList.Add(target);
            using var p = Process.Start(command) ?? throw new IOException();
            try { await p.WaitForExitAsync(token); }
            catch (OperationCanceledException) { if (!p.HasExited) p.Kill(); await p.WaitForExitAsync(); throw; }
            if (p.ExitCode != 0 || new FileInfo(target).Length != size) throw new InvalidDataException();
            using var stream = File.OpenRead(target);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 24000000 });
            return XElement.Load(reader);
        }
        finally
        {
            File.Delete(source); File.Delete(target); dir.Delete();
        }
    }
    static bool Eq(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    static string Code(XElement e, string name) => (string?)e.Attribute(name) ?? "";
    internal static async Task<List<Offer>> Dell(Computer pc, int build, CancellationToken token)
    {
        var index = await Cabinet(new("https://downloads.dell.com/catalog/CatalogIndexPC.cab"), token);
        var ns = index.Name.Namespace;
        var matches = from groupNode in index.Elements(ns + "GroupManifest")
                      where Code(groupNode, "type") == "MTPDK"
                      from model in groupNode.Descendants(ns + "Model")
                      let id = Code(model, "systemID")
                      let label = ((string?)model.Parent?.Element(ns + "Display") + " " + (string?)model.Element(ns + "Display")).Trim()
                      where Eq(label, pc.Model.Trim()) && (string.IsNullOrEmpty(pc.SystemCode) || Eq(id, pc.SystemCode))
                      from entry in groupNode.Elements(ns + "ManifestInformation")
                      where Code(entry, "id") == Code(groupNode, "latest")
                      select (id, entry);
        var entries = matches.Take(2).ToArray();
        if (entries.Length != 1) return [];
        var (code, manifest) = entries[0];
        var path = Code(manifest, "path");
        var hash = manifest.Descendants(ns + "Hash").SingleOrDefault(h => Code(h, "algorithm") == "SHA256")?.Value;
        if (hash == null || !Regex.IsMatch(path, @"^FOLDER\w+/\d+/[\w-]+\.cab$")) throw new InvalidDataException();
        var source = new Uri("https://downloads.dell.com/" + path);
        var root = await Cabinet(source, token, hash);
        if (Code(root, "identifier") != Code(manifest, "id")) throw new InvalidDataException();
        return DellEntries(root, code, build, source);
    }
    internal static List<Offer> DellEntries(XElement root, string code, int build, Uri source)
    {
        var ns = root.Name.Namespace;
        List<Offer> offers = [];
        foreach (var package in root.Elements(ns + "SoftwareComponent"))
        {
            if ((string?)package.Element(ns + "ComponentType")?.Attribute("value") != "DRVR" ||
                !package.Descendants(ns + "Model").Any(m => Eq(Code(m, "systemID"), code)) ||
                !package.Descendants(ns + "OperatingSystem").Any(x => Code(x, "osArch") == "x64" &&
                    x.Value.Trim() == (build >= 22000 ? "Windows 11" : "Windows 10"))) continue;
            foreach (var dev in package.Descendants(ns + "Device"))
            {
                if (Code(dev, "infType") != "base" || Code(dev, "componentType") != "DRVR" ||
                    !Version.TryParse(Code(dev, "version"), out var v) || v.Revision < 0) continue;
                foreach (var p in dev.Elements(ns + "PCIInfo"))
                {
                    string[] fields = ["vendorID", "deviceID", "subDeviceID", "subVendorID"];
                    var parts = fields.Select(x => Code(p, x)).ToArray();
                    if (parts.Any(x => !Regex.IsMatch(x, "^[A-Fa-f0-9]{4}$") || x == "0000")) continue;
                    offers.Add(new($@"PCI\VEN_{parts[0]}&DEV_{parts[1]}&SUBSYS_{parts[2]}{parts[3]}", v, source));
                }
            }
        }
        return offers;
    }
    internal static async Task<List<Offer>> HP(Computer pc, int build, CancellationToken token)
    {
        if (!Regex.IsMatch(pc.Board, "^[0-9a-fA-F]{4}$")) return [];
        var index = await Cabinet(new("https://hpia.hpcloud.hp.com/ref/platformList.cab"), token);
        var os = index.Elements("Platform").Where(x => Eq(x.Element("SystemID")?.Value, pc.Board) &&
            x.Elements("ProductName").Any(p => Eq(p.Value, pc.Model))).SelectMany(p => p.Elements("OS"))
            .FirstOrDefault(x => x.Element("OSArchitecture")?.Value == "64" && x.Element("OSBuildId")?.Value == build.ToString(CultureInfo.InvariantCulture));
        if (os?.Element("OSReleaseIdFilename")?.Value is not string release || !Regex.IsMatch(release, @"^\d{2}(H[12]|\d{2})$")) return [];
        var id = pc.Board.ToLowerInvariant();
        var source = new Uri($"https://hpia.hpcloud.hp.com/ref/{id}/{id}_64_{(build >= 22000 ? "11" : "10")}.0.{release.ToLowerInvariant()}.cab");
        var catalog = await Cabinet(source, token);
        return HpEntries(catalog, pc, build, source);
    }
    internal static List<Offer> HpEntries(XElement root, Computer pc, int build, Uri uri)
    {
        if (root.Element("HPReference")?.Value != "Yes" || !Eq(root.Descendants("SystemID").FirstOrDefault()?.Value, pc.Board) ||
            root.Descendants("OSBuildNumber").FirstOrDefault()?.Value != build.ToString(CultureInfo.InvariantCulture)) return [];
        List<Offer> result = [];
        foreach (var item in root.Descendants("Device"))
        {
            var id = item.Element("DeviceId")?.Value;
            if (string.IsNullOrEmpty(id) || item.Element("Solutions")?.Element("UpdateInfo") == null ||
               !Version.TryParse(item.Element("DriverVersion")?.Value, out var version) || version.Revision < 0) continue;
            if (id.Contains("SUBSYS_", StringComparison.OrdinalIgnoreCase) ||
               Regex.IsMatch(id, @"^USB\\VID_[\dA-F]{4}&PID_[\dA-F]{4}&REV_[\dA-F]{4}$", RegexOptions.IgnoreCase))
                result.Add(new(id, version, uri));
        }
        return result;
    }
}
