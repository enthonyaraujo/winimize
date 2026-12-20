using System.Net.Http;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Text;

namespace Winimize;

internal record Computer(string ComputerMaker, string Model, Device[] Devices, string Board = "", string BoardMaker = "", string SystemCode = "");
internal record Device(string Name, string Maker, string Provider, string Version, int Code, string Hardware, string Class)
{
    // Some software and unknown PnP devices have no hardware ID at all.
    public string Hardware { get; init; } = Hardware ?? string.Empty;
    public string Maker { get; init; } = Maker ?? string.Empty;
    public string Provider { get; init; } = Provider ?? string.Empty;
    public string Version { get; init; } = Version ?? string.Empty;
    public string Class { get; init; } = Class ?? string.Empty;
    public string State => Code switch { 28 => "Driver ausente", 22 => "Desativado · 22", 0 => "Verificação manual", _ => "Problema · " + Code };
    public bool Is(string vendor) => Vendors.Match(Maker, vendor) || Vendors.Match(Provider, vendor);
}
internal record Offer(string Id, Version Version, Uri Source, string Label = "", string? PublicVersion = null, string? InstalledPublic = null)
{
    internal string Published => PublicVersion ?? Version.ToString();
}
internal record SourceReport(string Name, Uri Source, Func<Device, bool> Applies, List<Offer> Offers, string? Error);
internal record Scan(SourceReport[] Reports)
{
    public Offer? Best(Device d) => Vendors.Compare(d, Reports.Where(x => x.Applies(d)).SelectMany(x => x.Offers));
    public string State(Device d)
    {
        if (d.Code != 0) return d.State;
        var best = Best(d);
        if (best != null) return best.Version > Version.Parse(d.Version) ? "Atualização disponível" : "Sem versão superior";
        var applicable = Reports.Where(x => x.Applies(d)).ToArray();
        if (applicable.Length == 0) return "Verificação manual";
        return applicable.All(x => x.Error != null) ? "Consulta incompleta" : "Sem correspondência";
    }
}
internal static partial class Vendors
{
    static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, AutomaticDecompression = DecompressionMethods.All })
    { Timeout = TimeSpan.FromSeconds(14), MaxResponseContentBufferSize = 6000000 };
    static Vendors() { Client.DefaultRequestHeaders.UserAgent.ParseAdd("Winimize/1.0"); }
    static readonly (string Maker, string Page)[] Oem = [
        ("LENOVO","https://pcsupport.lenovo.com/br/pt/"),("DELL","https://www.dell.com/support/home/pt-br?app=drivers"),
        ("HP","https://support.hp.com/br-pt/drivers"),("HEWLETT-PACKARD","https://support.hp.com/br-pt/drivers"),
        ("ASUSTEK","https://www.asus.com/br/support/download-center/"),("ACER","https://www.acer.com/br-pt/support/drivers-and-manuals"),
        ("SAMSUNG","https://www.samsung.com/br/support/downloadcenter/"),("MICRO-STAR","https://www.msi.com/support/download"),
        ("GIGABYTE","https://www.gigabyte.com/Support"),
        ("ASUS","https://www.asus.com/support/download-center/"),("ASROCK","https://www.asrock.com/support/"),
        ("MICROSOFT CORPORATION","https://support.microsoft.com/surface"),("HUAWEI","https://consumer.huawei.com/en/support/driver-list/"),
        ("LG","https://www.lg.com/us/support/software-firmware-drivers"),("POSITIVO","https://www.meupositivo.com.br/para-voce/suporte-tecnico/drivers"),
        ("RAZER","https://mysupport.razer.com/"),("FUJITSU","https://support.ts.fujitsu.com/"),("MSI","https://www.msi.com/support/download"),
        ("TOSHIBA","https://support.dynabook.com/drivers"),("DYNABOOK","https://support.dynabook.com/drivers"),
        ("VAIO","https://support.us.vaio.com/"),("FRAMEWORK","https://knowledgebase.frame.work/")];
    static readonly (string Maker, string Page)[] Parts = [
        ("INTEL","https://www.intel.com.br/content/www/br/pt/download-center/home.html"),
        ("NVIDIA","https://www.nvidia.com/pt-br/drivers/"),("AMD","https://www.amd.com/pt/support/download/drivers.html"),
        ("ADVANCED MICRO DEVICES","https://www.amd.com/pt/support/download/drivers.html"),
        ("LOGITECH","https://support.logi.com/"),("REALTEK","https://www.realtek.com/"),
        ("MEDIATEK","https://www.mediatek.com/"),("QUALCOMM","https://www.qualcomm.com/support"),("BROADCOM","https://www.broadcom.com/support/download-search"),
        ("EPSON","https://epson.com.br/Suporte/sl/s"),("CANON","https://www.usa.canon.com/support"),("BROTHER","https://support.brother.com/"),
        ("CORSAIR","https://www.corsair.com/us/en/s/downloads"),("WACOM","https://www.wacom.com/en-us/support/product-support/drivers"),
        ("SYNAPTICS","https://www.synaptics.com/products/displaylink-graphics/downloads"),("TP-LINK","https://www.tp-link.com/br/support/download/"),
        ("CREATIVE","https://support.creative.com/"),("STEELSERIES","https://steelseries.com/gg"),("ELGATO","https://www.elgato.com/us/en/s/downloads"),
        ("KINGSTON","https://www.kingston.com/en/support"),("WESTERN DIGITAL","https://support-en.wd.com/"),("SANDISK","https://support-en.sandisk.com/"),
        ("SEAGATE","https://www.seagate.com/support/"),("CRUCIAL","https://www.crucial.com/support")];
    internal static bool Match(string maker, string prefix) => maker.Equals(prefix, StringComparison.OrdinalIgnoreCase) || (maker.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && maker.Length > prefix.Length && !char.IsLetterOrDigit(maker[prefix.Length]));

    static readonly string[] CatalogHosts = ["download.lenovo.com", "downloads.dell.com", "hpia.hpcloud.hp.com", "gfwsl.geforce.com", "www.intel.com", "www.acer.com", "www.asus.com", "www.amd.com", "www.nvidia.com"];
    internal static bool Trusted(Uri uri) => uri.IsAbsoluteUri && uri.Scheme == "https" && uri.UserInfo == "" && uri.IsDefaultPort &&
        (CatalogHosts.Contains(uri.IdnHost) || Oem.Concat(Parts).Any(x => new Uri(x.Page).IdnHost == uri.IdnHost));
    static async Task<HttpResponseMessage> Request(Uri uri, CancellationToken token, bool headersOnly)
    {
        var origin = uri.IdnHost;
        for (int i = 0; i < 4; i++)
        {
            if (!Trusted(uri) || uri.IdnHost != origin || Regex.IsMatch(uri.AbsolutePath, @"\.(exe|msi|msix|zip|dll|sys|inf|iso|7z)$", RegexOptions.IgnoreCase))
                throw new InvalidDataException("Destino não permitido.");
            var result = await Client.GetAsync(uri, headersOnly ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead, token);
            if (result.IsSuccessStatusCode) return result;
            using (result)
            {
                if ((int)result.StatusCode is < 300 or > 399 || result.Headers.Location == null) result.EnsureSuccessStatusCode();
                uri = new Uri(uri, result.Headers.Location!);
            }
        }
        throw new InvalidDataException("Redirecionamento excessivo.");
    }
    static async Task<byte[]> Fetch(Uri uri, CancellationToken token)
    {
        if (!CatalogHosts.Contains(uri.IdnHost)) throw new InvalidDataException();
        using var r = await Request(uri, token, false);
        return await r.Content.ReadAsByteArrayAsync(token);
    }
    static async Task<string> Text(Uri uri, CancellationToken token) => Encoding.UTF8.GetString(await Fetch(uri, token)).TrimStart('\uFEFF');
    public static async Task<Uri> Check(string url)
    {
        using var r = await Request(new Uri(url), CancellationToken.None, true);
        var page = r.RequestMessage!.RequestUri!;
        if (r.Content.Headers.ContentType?.MediaType is not ("text/html" or "application/xhtml+xml")) throw new InvalidDataException("A fonte não retornou uma página de suporte.");
        return page;
    }
    public static string? Page(Computer computer, Device d)
    {
        if (!d.Hardware.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase))
            foreach (var (maker, page) in Oem) if (Match(computer.ComputerMaker, maker)) return page;
        foreach (var (maker, page) in Parts.Concat(Oem)) if (d.Is(maker)) return page;
        return null;
    }
    static bool KnownModel(string? model) => model != null && Regex.IsMatch(model, @"^[a-zA-Z0-9][a-zA-Z0-9 +_.()-]{2,68}$") && model.Any(char.IsDigit);
    public static async Task<Scan> ScanAll(Computer pc, CancellationToken token = default)
    {
        if (RuntimeInformation.OSArchitecture != Architecture.X64) return new([]);
        int build = Environment.OSVersion.Version.Build;
        if (build < 10240) return new([]);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(42));
        using var limit = new SemaphoreSlim(3);
        List<Task<SourceReport>> tasks = [];
        async Task<SourceReport> Query(string name, Uri url, Func<Device, bool> applies, Func<CancellationToken, Task<List<Offer>>> read)
        {
            try
            {
                await limit.WaitAsync(timeout.Token);
                try { return new(name, url, applies, await read(timeout.Token), null); }
                finally { limit.Release(); }
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                string error = e switch
                {
                    OperationCanceledException => "tempo esgotado",
                    HttpRequestException h when h.StatusCode != null => "HTTP " + (int)h.StatusCode,
                    HttpRequestException => "sem conexão com a fonte",
                    _ => "formato ou integridade não confirmado"
                };
                return new(name, url, applies, [], error);
            }
        }
        void Add(string label, Uri uri, Func<Device, bool> applies, Func<CancellationToken, Task<List<Offer>>> read)
            => tasks.Add(Query(label, uri, applies, read));
        bool OEM(string name) => Match(pc.ComputerMaker, name);
        static bool All(Device d) => true;
        if (OEM("LENOVO")) Add("Lenovo", new("https://download.lenovo.com/catalog/"), All, t => Lenovo(pc, t));
        if (OEM("DELL")) Add("Dell", new("https://downloads.dell.com/catalog/CatalogIndexPC.cab"), All, t => Dell(pc, build, t));
        if (OEM("HP") || OEM("HEWLETT-PACKARD")) Add("HP", new("https://hpia.hpcloud.hp.com/ref/platformList.cab"), All, t => HP(pc, build, t));
        if (OEM("ACER") && KnownModel(pc.Model))
        {
            var uri = new Uri("https://www.acer.com/gb-en/support/product-support/" + Uri.EscapeDataString(pc.Model) + "/downloads");
            Add("Acer", uri, All, async t => Acer(pc, build, uri, await Text(uri, t)));
        }
        if (OEM("ASUS") || OEM("ASUSTEK") || Match(pc.BoardMaker, "ASUSTEK"))
        {
            var model = KnownModel(pc.Board) ? pc.Board : pc.Model;
            if (KnownModel(model))
            {
                var uri = new Uri("https://www.asus.com/supportonly/" + Uri.EscapeDataString(model.ToLowerInvariant()) + "/helpdesk_download/");
                Add("ASUS", uri, All, async t => Asus(pc, model, build, uri, await Text(uri, t)));
            }
        }
        var intel = new Uri("https://www.intel.com/content/www/us/en/download/19351/intel-wireless-wi-fi-drivers-for-windows-10-and-windows-11.html");
        if (pc.Devices.Any(IsWifi)) Add("Intel Wi-Fi", intel, IsWifi, async t => Intel(pc, intel, await Text(intel, t)));
        foreach (var d in pc.Devices.Where(x => Eq(x.Class, "Display") && x.Code == 0).DistinctBy(x => x.Hardware).Take(12))
        {
            if (NvidiaEndpoint(d, build) is Uri nv)
                Add("NVIDIA", nv, x => x == d, async t => Nvidia(d, build, nv, await Text(nv, t)));
            if (AmdEndpoint(d) is Uri amd)
                Add("AMD", amd, x => x == d, t => Amd(d, build, amd, t));
        }
        foreach (var (page, devices) in TableSources(pc))
            Add(page.Host, page, d => devices.Contains(d), t => Tables(page, devices, pc.Model, build, t));
        var reports = await Task.WhenAll(tasks);
        token.ThrowIfCancellationRequested();
        // The OEM catalogs also list devices supplied in other configurations.
        // Retain only entries that can match a local device.
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var device in pc.Devices)
        {
            if (string.IsNullOrWhiteSpace(device.Hardware)) continue;
            ids.Add(device.Hardware);
            int rev = device.Hardware.IndexOf("&REV_", StringComparison.OrdinalIgnoreCase);
            if (rev > 0) ids.Add(device.Hardware[..rev]);
        }
        return new(reports.Select(r => r with { Offers = r.Offers.Where(o => ids.Contains(o.Id)).Distinct().ToList() }).ToArray());
    }
    internal static Offer? Compare(Device d, IEnumerable<Offer> offers)
    {
        if (d.Code != 0 || !Version.TryParse(d.Version, out var local) || local.Revision < 0 || string.IsNullOrWhiteSpace(d.Hardware) ||
           d.Class.Equals("Firmware", StringComparison.OrdinalIgnoreCase)) return null;
        return offers.Where(x => x.Version.Revision >= 0 && local.Major == x.Version.Major &&
             (Eq(d.Hardware, x.Id) || d.Hardware.StartsWith(x.Id + "&REV_", StringComparison.OrdinalIgnoreCase)))
             .MaxBy(x => x.Version);
    }
}
