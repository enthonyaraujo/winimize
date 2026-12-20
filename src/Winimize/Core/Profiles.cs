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
    public static IEnumerable<Setting> BackgroundItems()
    {
        foreach (var (family, title) in Background)
        {
            var path = Current + @"BackgroundAccessApplications\" + family;
            using var sub = Registry.CurrentUser.OpenSubKey(path);
            if (sub == null) continue;
            foreach (string field in new[] { "Disabled", "DisabledByUser" })
                yield return new("bg." + family + "." + field, "Limitar " + title + " em segundo plano", path, field, Value.Dword(1), "Pode afetar avisos e sincronização. Confirmar em Configurações.");
        }
    }
    public static Setting Startup(string name, bool folder)
    {
        var key = folder ? "StartupFolder" : "Run";
        var data = new byte[12]; data[0] = 3;
        return new("startup." + key + "." + name, "Não iniciar " + name, Current + @"Explorer\StartupApproved\" + key, name, new("Binary", Convert.ToBase64String(data)), "Somente no próximo logon desta conta.", true);
    }
}
