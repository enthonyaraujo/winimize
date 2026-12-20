using System.Net;
using System.Text.RegularExpressions;

namespace Winimize;

internal static partial class Vendors
{
    // The model and hardware ID stay local. Only follow model links on the same
    // official support site, and only when they identify a unique product page.
    static bool ValidTableDevice(Device d) => d.Code == 0 && Version.TryParse(d.Version, out var v) && v.Revision >= 0 &&
        !Eq(d.Class, "Firmware") && !Eq(d.Class, "SoftwareComponent") &&
        Regex.IsMatch(d.Hardware, @"^(PCI\\VEN_|USB\\VID_|(?:INTEL|HD)AUDIO\\FUNC_|HID\\VID_|ACPI\\)", RegexOptions.IgnoreCase);
    static bool IsModel(string text) => text.Length is >= 5 and <= 100 &&
        Regex.IsMatch(text, @"[a-zA-Z]{1,10}[- ]?(?:\d{3,}|\d{2}-\d{2,})[a-zA-Z0-9]*", RegexOptions.IgnoreCase);
    static bool ExactName(string a, string b) => Eq(WebUtility.HtmlDecode(a).Trim(), b.Trim()) && IsModel(b);
    internal static List<Offer> TableEntries(string html, Uri page, Device[] devices, int build)
    {
        List<Offer> offers = [];
        var os = build >= 22000 ? "Windows 11" : "Windows 10";
        var other = build >= 22000 ? "Windows 10" : "Windows 11";
        foreach (Match row in Regex.Matches(html, @"<tr\b[^>]*>(.*?)</tr>", RegexOptions.Singleline | RegexOptions.IgnoreCase, Bound).Take(750))
        {
            if (row.Length > 16000) continue;
            var cells = Regex.Matches(row.Groups[1].Value, @"<td\b[^>]*>(.*?)</td>", RegexOptions.Singleline | RegexOptions.IgnoreCase, Bound)
                .Select(c => Plain(c.Groups[1].Value)).ToArray();
            var line = string.Join(" ", cells);
            if (!Has(line, os) || Has(line, other) || !Regex.IsMatch(line, @"\b(x64|64[- ]?bit|amd64)\b", RegexOptions.IgnoreCase) ||
               Regex.IsMatch(line, @"\b(arm64|x86|beta|firmware|BIOS|preview|32[- ]?bit|package)\b", RegexOptions.IgnoreCase) ||
               !Regex.IsMatch(line, @"\bdriver(s)?\b", RegexOptions.IgnoreCase)) continue;
            var versions = cells.Select(c => Find(c, @"^(?:Driver Version\s*:?\s*|v)?(\d{1,5}\.\d{1,5}\.\d{1,5}\.\d{1,5})$"))
                .Where(m => m.Success).Select(m => Version.Parse(m.Groups[1].Value)).Distinct().ToArray();
            if (versions.Length != 1 || versions[0].Revision < 0) continue;
            foreach (var d in devices)
            {
                if (!ValidTableDevice(d) || !cells.Any(c => Eq(c, d.Hardware) ||
                    (ExactName(c, d.Name) && !d.Hardware.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase) &&
                    !d.Hardware.Contains("&REV_", StringComparison.OrdinalIgnoreCase)))) continue;
                offers.Add(new(d.Hardware, versions[0], page, "Tabela oficial · " + os + " x64"));
            }
        }
        return offers;
    }
    static async Task<string> HtmlOnly(Uri page, CancellationToken token)
    {
        using var response = await Request(page, token, true);
        if (response.Content.Headers.ContentType?.MediaType is not ("text/html" or "application/xhtml+xml") ||
           response.Content.Headers.ContentDisposition?.DispositionType == "attachment") throw new InvalidDataException();
        await response.Content.LoadIntoBufferAsync(3500000, token);
        return await response.Content.ReadAsStringAsync(token);
    }
    internal static Uri? ModelLink(string html, Uri origin, Device[] devices, string model)
    {
        var candidates = new HashSet<Uri>();
        foreach (Match link in Regex.Matches(html, "<a\\b[^>]*?\\bhref\\s*=\\s*[\"']([^\"']+)[\"'][^>]*>(.*?)</a>", RegexOptions.Singleline | RegexOptions.IgnoreCase, Bound).Take(1250))
        {
            var caption = Plain(link.Groups[2].Value);
            if (!ExactName(caption, model) && !devices.Any(x => ExactName(caption, x.Name))) continue;
            if (!Uri.TryCreate(origin, WebUtility.HtmlDecode(link.Groups[1].Value), out var target) ||
               !Trusted(target) || target.Host != origin.Host || target.Query != "" || target.Fragment != "" || target == origin ||
               !Regex.IsMatch(target.AbsolutePath, @"^/[a-zA-Z0-9_/-]+(?:\.html?)?/?$") ||
               !Regex.IsMatch(target.AbsolutePath, @"support|drivers|helpdesk|product", RegexOptions.IgnoreCase)) continue;
            candidates.Add(target);
        }
        return candidates.Count == 1 ? candidates.Single() : null;
    }
    static async Task<List<Offer>> Tables(Uri source, Device[] devices, string model, int build, CancellationToken token)
    {
        var html = await HtmlOnly(source, token);
        var offers = TableEntries(html, source, devices, build);
        if (ModelLink(html, source, devices, model) is Uri product)
            offers.AddRange(TableEntries(await HtmlOnly(product, token), product, devices, build));
        return offers;
    }
    internal static IEnumerable<(Uri Source, Device[] Devices)> TableSources(Computer pc)
    {
        var groups = new Dictionary<Uri, List<Device>>();
        void Add(string page, Device device)
        {
            var url = new Uri(page);
            if (!groups.TryGetValue(url, out var group)) groups[url] = group = [];
            if (!group.Contains(device)) group.Add(device);
        }
        foreach (var d in pc.Devices.Where(ValidTableDevice))
        {
            var external = d.Hardware.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase) || d.Hardware.StartsWith(@"HID\", StringComparison.OrdinalIgnoreCase);
            if (!external)
            {
                var oem = Oem.FirstOrDefault(x => Match(pc.ComputerMaker, x.Maker) || Match(pc.BoardMaker, x.Maker));
                if (oem.Page != null && oem.Maker is not ("ASUS" or "ASUSTEK" or "LENOVO" or "DELL" or "ACER" or "HP" or "HEWLETT-PACKARD"))
                    Add(oem.Page, d);
            }
            if (IsWifi(d) || Eq(d.Class, "Display") && (NvidiaEndpoint(d, 26100) != null || AmdEndpoint(d) != null)) continue;
            var part = Parts.Concat(Oem).FirstOrDefault(x => d.Is(x.Maker));
            if (part.Page != null && part.Maker is not ("ACER" or "DELL" or "HP" or "LENOVO")) Add(part.Page, d);
        }
        foreach (var (url, devices) in groups) yield return (url, devices.ToArray());
    }
}
