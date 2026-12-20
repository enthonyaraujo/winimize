using Microsoft.Win32;

namespace Winimize;

internal static class Profiles
{
    const string Edge = @"Software\Policies\Microsoft\Edge";
    const string Current = @"Software\Microsoft\Windows\CurrentVersion\";
    public static readonly Setting[] Items = [
        new("edgeStart","Desligar inicialização acelerada do Edge",Edge,"StartupBoostEnabled",Value.Dword(0),"A primeira abertura pode demorar mais."),
        new("edgeBg","Limitar o Edge após fechar a janela",Edge,"BackgroundModeEnabled",Value.Dword(0),"Extensões podem parar de enviar notificações."),
        new("widgets","Ocultar Widgets da barra de tarefas",Current+@"Explorer\Advanced","TaskbarDa",Value.Dword(0),"Oculta o atalho em versões compatíveis do Windows 11."),
        new("motion","Reduzir animações de janelas",@"Control Panel\Desktop\WindowMetrics","MinAnimate",new("String","0"),"Remove o efeito ao minimizar e restaurar."),
        new("glass","Desativar transparência",Current+@"Themes\Personalize","EnableTransparency",Value.Dword(0),"Usa fundos opacos."),
        new("restart","Não reabrir aplicativos da sessão anterior",@"Software\Microsoft\Windows NT\CurrentVersion\Winlogon","RestartApps",Value.Dword(0),"Muda a retomada de aplicativos reiniciáveis da conta.",true)
    ];
    public static readonly Dictionary<string, string> Background = new()
    {
        ["Microsoft.BingWeather_8wekyb3d8bbwe"] = "Clima",
        ["Microsoft.BingNews_8wekyb3d8bbwe"] = "Notícias",
        ["Microsoft.MicrosoftSolitaireCollection_8wekyb3d8bbwe"] = "Solitaire",
        ["Microsoft.WindowsMaps_8wekyb3d8bbwe"] = "Mapas",
        ["Microsoft.GetHelp_8wekyb3d8bbwe"] = "Obter Ajuda",
        ["Microsoft.Getstarted_8wekyb3d8bbwe"] = "Dicas",
        ["Microsoft.WindowsFeedbackHub_8wekyb3d8bbwe"] = "Feedback Hub",
        ["Microsoft.ZuneVideo_8wekyb3d8bbwe"] = "Filmes e TV",
        ["Microsoft.YourPhone_8wekyb3d8bbwe"] = "Vincular ao Celular",
        ["Microsoft.Todos_8wekyb3d8bbwe"] = "To Do",
        ["microsoft.windowscommunicationsapps_8wekyb3d8bbwe"] = "Email e Calendário",
        ["Microsoft.OutlookForWindows_8wekyb3d8bbwe"] = "Outlook"
    };
    static readonly Dictionary<string,string> Additional = new()
    {
        ["Microsoft.Copilot_8wekyb3d8bbwe"] = "Copilot",
        ["Microsoft.MicrosoftOfficeHub_8wekyb3d8bbwe"] = "Microsoft 365 Copilot",
        ["Clipchamp.Clipchamp_yxz26nhyzhsrt"] = "Clipchamp",
        ["MSTeams_8wekyb3d8bbwe"] = "Teams"
    };
    internal static bool Optional(Setting item) => Additional.Keys.Any(k => item.Id.StartsWith("bg." + k + ".", StringComparison.Ordinal));
    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, ExactSpelling = true)]
    static extern int GetPackagesByPackageFamily(string family, ref uint count, IntPtr names, ref uint length, IntPtr buffer);
    internal static bool Installed(string family)
    {
        uint count = 0, length = 0;
        return GetPackagesByPackageFamily(family, ref count, IntPtr.Zero, ref length, IntPtr.Zero) == 122 && count > 0;
    }
    internal static bool Available(Setting item)
    {
        var family = item.Path.Split('\\').Last();
        try
        {
            using var sub = Registry.CurrentUser.OpenSubKey(item.Path);
            return sub != null && Installed(family) && (!Additional.ContainsKey(family) ||
                sub.GetValue("Disabled") is 0 or 1 || sub.GetValue("DisabledByUser") is 0 or 1);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            return false;
        }
    }
    public static IEnumerable<Setting> BackgroundItems(History? saved = null)
    {
        foreach (var (family, title) in Background.Concat(Additional))
        {
            var path = Current + @"BackgroundAccessApplications\" + family;
            foreach (string field in new[] { "Disabled", "DisabledByUser" })
            {
                var item = new Setting("bg." + family + "." + field, "Limitar " + title + " em segundo plano", path, field,
                    Value.Dword(1), "Pode interromper notificações e sincronização. Confira nas Configurações.");
                if (saved?.Changes.ContainsKey(item.Id) == true || Available(item)) yield return item;
            }
        }
    }
    public static bool KnownTarget(Setting item)
    {
        if (Items.Contains(item)) return true;
        if (item.Id.StartsWith("bg."))
        {
            var family = item.Path.Split('\\').Last();
            return (Background.ContainsKey(family) || Additional.ContainsKey(family)) &&
                item.Path == Current + @"BackgroundAccessApplications\" + family &&
                item.Name is "Disabled" or "DisabledByUser" && item.Id == $"bg.{family}.{item.Name}" && item.Target == Value.Dword(1);
        }
        if (!item.Id.StartsWith("startup.") || item.Name.Length is < 1 or >= 256 || item.Name.Contains('\0')) return false;
        var expected = Startup(item.Name, item.Path.EndsWith(@"\StartupFolder", StringComparison.Ordinal));
        return item.Path == expected.Path && (item.Target == expected.Target || item.Target == Startup(item.Name, false, true).Target) &&
            item.Id.StartsWith(expected.Id + ".", StringComparison.Ordinal) && item.Id.Length == expected.Id.Length + 65 &&
            item.Id[^64..].All(Uri.IsHexDigit);
    }
    public static Setting Startup(string name, bool folder, bool enable = false)
    {
        var key = folder ? "StartupFolder" : "Run";
        var data = new byte[12]; data[0] = enable ? (byte)2 : (byte)3;
        return new("startup." + key + "." + name, (enable ? "Iniciar " : "Não iniciar ") + name, Current + @"Explorer\StartupApproved\" + key, name, new("Binary", Convert.ToBase64String(data)), "Somente no próximo logon desta conta.", true);
    }
}
