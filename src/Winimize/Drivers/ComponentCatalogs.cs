using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Winimize;

internal static partial class Vendors
{
    const string Four = @"\b\d{1,5}\.\d{1,5}\.\d{1,5}\.\d{1,5}\b";
    static readonly TimeSpan Bound = TimeSpan.FromSeconds(1);
    static Match Find(string input, string pattern) => Regex.Match(input, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline, Bound);
    static string Plain(string html) => Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " ", RegexOptions.None, Bound)), @"\s+", " ").Trim();
    static bool Has(string s, string t) => s.Contains(t, StringComparison.OrdinalIgnoreCase);

    internal static Uri? NvidiaEndpoint(Device d, int build)
    {
        var id = Find(d.Hardware, @"^PCI\\VEN_10DE&DEV_([0-9a-f]{4})&SUBSYS_[0-9a-f]{8}").Groups[1].Value;
        if (id == "" || !Has(d.Name, "GeForce") || !d.Is("NVIDIA")) return null;
        return new Uri($"https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup&osID={(build >= 22000 ? 135 : 57)}&languageCode=1033&isWHQL=1&dch=1&upCRD=0&sort1=0&numberOfResults=1&deviceID={id}");
    }
    internal static List<Offer> Nvidia(Device device, int build, Uri source, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.GetProperty("Success").ToString() != "1") return [];
        var echo = root.GetProperty("Request")[0];
        var data = root.GetProperty("IDS")[0].GetProperty("downloadInfo");
        string Value(string key) => Uri.UnescapeDataString(data.GetProperty(key).ToString());
        var os = build >= 22000 ? "Windows 11" : "Windows 10";
        if (source != NvidiaEndpoint(device, build) || !source.Query.EndsWith("deviceID=" + echo.GetProperty("deviceID").ToString(), StringComparison.OrdinalIgnoreCase)
            || echo.GetProperty("osID").ToString() != (build >= 22000 ? "135" : "57") || !Has(Value("OSName"), os) ||
            Value("IsWHQL") != "1" || Value("IsBeta") != "0" || Value("IsActive") != "1" || Value("Is64Bit") != "1" ||
            Value("IsCRD") != "0" || !Has(Value("Name"), "GeForce Game Ready") ||
            !Regex.IsMatch(Value("Version"), @"^\d{3}\.\d{2}$") || !Regex.IsMatch(Value("ID"), @"^\d+$")) return [];
        if (!Version.TryParse(device.Version, out var v) || v.Revision is < 0 or > 9999 || v.Build is < 10 or > 19) return [];
        // NVIDIA uses the last five digits of the Windows display driver as the public version.
        var release = Value("Version").Replace(".", "");
        var normalized = new Version(v.Major, v.Minor, 10 + int.Parse(release[..1]), int.Parse(release[1..]));
        var installed = (v.Build % 10).ToString() + (v.Revision / 100).ToString("00") + "." + (v.Revision % 100).ToString("00");
        return [new(device.Hardware,normalized,new Uri("https://www.nvidia.com/en-us/drivers/details/"+Value("ID")+"/"),
            "GeForce Game Ready WHQL · instalada "+installed,Value("Version"),installed)];
    }
    internal static Uri? AmdEndpoint(Device d)
    {
        if (!d.Hardware.StartsWith(@"PCI\VEN_1002&DEV_", StringComparison.OrdinalIgnoreCase) || !d.Is("AMD") && !d.Is("ADVANCED MICRO DEVICES")) return null;
        var model = Find(d.Name, @"Radeon(?:\(TM\)|™)?\s+RX\s+([5679]\d{3})(?:\s+(XTX|XT|GRE))?$");
        if (!model.Success) return null;
        string family = model.Groups[1].Value[..1] + "000";
        string suffix = model.Groups[2].Success ? "-" + model.Groups[2].Value.ToLowerInvariant() : "";
        return new($"https://www.amd.com/en/support/downloads/drivers.html/graphics/radeon-rx/radeon-rx-{family}-series/amd-radeon-rx-{model.Groups[1].Value}{suffix}.html");
    }
    static async Task<List<Offer>> Amd(Device d, int build, Uri source, CancellationToken token)
    {
        var html = await Text(source, token);
        var slug = source.Segments.Last().Replace(".html", "").Replace("-", " ");
        if (!Has(Plain(html).Replace("™", ""), slug[4..])) return [];
        var match = Find(html, @"Adrenalin (\d+\.\d+\.\d+) WHQL \(Recommended\)");
        if (!match.Success) return [];
        var url = "/en/resources/support-articles/release-notes/RN-RAD-WIN-" + match.Groups[1].Value.Replace(".", "-") + ".html";
        if (!Has(html, url)) return [];
        var notes = new Uri(source, url);
        var text = Plain(await Text(notes, token)).Replace("®", "");
        if (!Has(text, build >= 22000 ? "Windows 11" : "Windows 10")) return [];
        var versions = Regex.Matches(text, @"Windows Driver Store Version\s+(" + Four + ")", RegexOptions.IgnoreCase, Bound)
            .Select(x => Version.Parse(x.Groups[1].Value)).Distinct().ToArray();
        if (!Version.TryParse(d.Version, out var local)) return [];
        // Some releases cover different GPU families with independent driver branches.
        if (versions.Length > 1) versions = versions.Where(x => x.Build / 1000 == local.Build / 1000).ToArray();
        if (versions.Length != 1 || versions[0].Major != local.Major) return [];
        return [new(d.Hardware, versions[0], notes, "AMD Software Adrenalin " + match.Groups[1].Value + " WHQL")];
    }
    static bool IsWifi(Device d) => Eq(d.Class, "Net") && d.Is("Intel") &&
        d.Hardware.StartsWith(@"PCI\VEN_8086&DEV_", StringComparison.OrdinalIgnoreCase) && Find(d.Name, @"\b(?:AX|BE)\d{3}\b").Success;
    internal static List<Offer> Intel(Computer pc, Uri uri, string html)
    {
        List<Offer> result = [];
        foreach (Match row in Regex.Matches(html, @"<(?:tr|li)\b[^>]*>(.*?)</(?:tr|li)>", RegexOptions.Singleline | RegexOptions.IgnoreCase, Bound))
        {
            var text = Plain(row.Groups[1].Value);
            var matches = Regex.Matches(text, Four);
            if (text.Length > 420 || matches.Count != 1 || !Has(text, "Wi-Fi")) continue;
            foreach (var d in pc.Devices.Where(IsWifi))
            {
                var model = Find(d.Name, @"\b(?:AX|BE)\d{3}\b").Value;
                if (Find(text, @"\b" + model + @"\b").Success && Version.TryParse(matches[0].Value, out var v))
                    result.Add(new(d.Hardware, v, uri, "Intel Wi-Fi " + model));
            }
        }
        return result;
    }
    internal static List<Offer> Asus(Computer pc, string model, int build, Uri source, string html)
    {
        if (!Has(Plain(Find(html, @"<title>.*?</title>").Value), model)) return [];
        List<Offer> result = [];
        foreach (Match row in Regex.Matches(html, @"<div[^>]+fileTitle[^>]+>(.*?)</div>", RegexOptions.Singleline | RegexOptions.IgnoreCase, Bound))
        {
            foreach (var entry in Regex.Split(WebUtility.HtmlDecode(row.Groups[1].Value), @"<br\s*/?>"))
            {
                var text = Plain(entry);
                if (!Has(text, build >= 22000 ? "Windows 11" : "Windows 10") || !Has(text, "64-bit") || Has(text, "Beta")) continue;
                var version = Find(text, @"(?<!\d)v?(" + Four[2..] + ")");
                if (!Version.TryParse(version.Groups[1].Value, out var v)) continue;
                var rtl = Find(text, @"RTL\s*(8125|8126|8168|8111)");
                foreach (var device in pc.Devices)
                {
                    if (rtl.Success && Eq(device.Class, "Net") && device.Hardware.StartsWith(@"PCI\VEN_10EC&DEV_" + rtl.Groups[1].Value + "&", StringComparison.OrdinalIgnoreCase))
                        result.Add(new(device.Hardware, v, source, "Realtek RTL" + rtl.Groups[1].Value));
                    else if (IsWifi(device) && Has(text, Find(device.Name, @"\b(?:AX|BE)\d{3}\b").Value))
                        result.Add(new(device.Hardware, v, source, "Intel Wi-Fi"));
                }
            }
        }
        return result;
    }
    internal static List<Offer> Acer(Computer pc, int build, Uri source, string html)
    {
        List<Offer> result = [];
        if (!Has(Plain(Find(html, @"<title>.*?</title>").Value).Replace('_', ' '), pc.Model.Replace('_', ' '))) return result;
        var os = build >= 22000 ? "Windows 11" : "Windows 10";
        var selected = Plain(Find(html, @"<option\b[^>]*selected[^>]*>.*?</option>").Value);
        foreach (Match row in Regex.Matches(html, @"<tr\b[^>]*>(.*?)</tr>", RegexOptions.IgnoreCase | RegexOptions.Singleline, Bound))
        {
            var cells = Regex.Matches(row.Value, @"<td\b[^>]*>(.*?)</td>", RegexOptions.IgnoreCase | RegexOptions.Singleline, Bound).Select(x => Plain(x.Groups[1].Value)).ToArray();
            if (cells.Length < 5 || !Version.TryParse(cells[4], out var v) || v.Revision < 0 || !Has(cells[1], "Driver") || Has(cells[1], "beta")) continue;
            var rowOS = WebUtility.HtmlDecode(row.Value).Replace("%20", " ").Replace("+", " ");
            if (!Has(rowOS, os) && !(Has(selected, os) && Has(selected, "64"))) continue;
            var vendor = cells[2] == "MTK" ? "MediaTek" : cells[2];
            foreach (var d in pc.Devices.Where(x => x.Is(vendor)))
            {
                bool valid = cells[0].ToUpperInvariant() switch
                {
                    "VGA" when vendor == "Intel" => Eq(d.Class, "Display") && Has(d.Hardware, @"PCI\VEN_8086") && Has(cells[1], "UMA"),
                    "VGA" when vendor == "NVIDIA" => Eq(d.Class, "Display") && Find(cells[1], @"RTX \d{4}").Value is { Length: > 0 } gpu && Has(d.Name, gpu),
                    "WIRELESS LAN" or "BLUETOOTH" => Eq(d.Class, cells[0] == "Bluetooth" ? "Bluetooth" : "Net") &&
                        Find(cells[1], @"(MT\d{4}|AX\d{3}|BE\d{3})").Value is { Length: > 0 } chip && Has(d.Name, chip),
                    "AUDIO" when vendor == "Realtek" => Eq(d.Class, "MEDIA") && Find(cells[1], @"ALC(\d{3,4})").Groups[1].Value is { Length: > 0 } codec && Has(d.Hardware, "DEV_" + codec.PadLeft(4, '0')),
                    "AIRPLANE MODE" => Has(d.Name, "Airplane Mode Controller"),
                    "INTEL GNA" => Has(d.Name, "GNA Scoring Accelerator"),
                    "IO DRIVERS" => Has(d.Name, "Serial IO") && Has(cells[1], "Serial IO"),
                    "MGMTENGINE" => Has(d.Name, "Management Engine Interface"),
                    "ISST" => Has(d.Name, "Smart Sound") && Eq(d.Class, "MEDIA"),
                    "APP BASE DRIVER" => Has(d.Name, "Application Base"),
                    _ => false
                };
                if (valid) result.Add(new(d.Hardware, v, source, cells[1]));
            }
        }
        return result;
    }
}
