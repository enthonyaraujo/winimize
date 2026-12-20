namespace Winimize;

internal record AppItem(string Name, string Impact, string Targets = "", string? Guide = null)
{
    public IEnumerable<string> Ids => Targets.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    public bool Default => Name != "Microsoft Edge";
}
internal record Inventory(string[] Current, string[] Future, string[] Optional, string[] Products, string Scope,
    string[]? Blocked = null, string[]? Unknown = null, string[]? Self = null, string[]? Other = null, bool PreviewOnly = false);
internal record AppState(string Presence, string Scope, bool Present = false, bool Selectable = false, bool Absent = false);
internal static class Catalog
{
    internal const string Programs = "ms-settings:appsfeatures", Features = "ms-settings:optionalfeatures";
    public static readonly AppItem[] All = [
        new("3D Viewer","Visualização de modelos 3D","Microsoft.Microsoft3DViewer"),
        new("Bing Search","Busca web integrada","Microsoft.BingSearch"),
        new("Clock","Alarmes, temporizadores e sessões de foco","Microsoft.WindowsAlarms"),
        new("Copilot","Aplicativo de IA da Microsoft","Microsoft.Copilot"),
        new("Cortana","Assistente legado","Microsoft.549981C3F5F10"),
        new("Dev Home","Painel para desenvolvimento","Microsoft.Windows.DevHome"),
        new("Family","Revisar supervisão familiar antes de remover","",Programs),
        new("Feedback Hub","Envio de comentários","Microsoft.WindowsFeedbackHub"),
        new("Game Assist","Assistente do Edge em jogos","Microsoft.Edge.GameAssist",Programs),
        new("Get Help","Suporte do Windows","Microsoft.GetHelp"),
        new("Mail and Calendar","Sincronize mensagens e calendários antes","microsoft.windowscommunicationsapps"),
        new("Maps","Mapas offline","Microsoft.WindowsMaps"),
        new("Mixed Reality","Recursos de realidade mista","Microsoft.MixedReality.Portal",Features),
        new("Movies & TV","Reprodução de mídia","Microsoft.ZuneVideo"),
        new("News","Notícias","Microsoft.BingNews"),
        new("Office 365 completo","Suite inteira, Word, Excel, PowerPoint, Outlook e demais. Salve o trabalho.","Microsoft.MicrosoftOfficeHub Microsoft.Office.Desktop",Programs),
        new("OneDrive","Verifique a sincronização e arquivos somente online em todas as contas","",Programs),
        new("OneNote","Sincronize todos os blocos de notas","Microsoft.Office.OneNote",Programs),
        new("Outlook for Windows","Sincronize mensagens e rascunhos","Microsoft.OutlookForWindows"),
        new("Paint 3D","Salve os projetos locais","Microsoft.MSPaint"),
        new("People","Contatos","Microsoft.People"),
        new("Power Automate","Verifique fluxos locais","Microsoft.PowerAutomateDesktop"),
        new("Quick Assist","Assistência remota","MicrosoftCorporationII.QuickAssist cap:App.Support.QuickAssist"),
        new("Skype","Mensagens e chamadas","Microsoft.SkypeApp"),
        new("Snipping Tool","Captura de tela e atalhos","Microsoft.ScreenSketch"),
        new("Solitaire Collection","Jogos de cartas","Microsoft.MicrosoftSolitaireCollection"),
        new("Sticky Notes","Exporte ou sincronize as notas antes","Microsoft.MicrosoftStickyNotes"),
        new("Teams","Conferências e início automático","MSTeams MicrosoftTeams",Programs),
        new("Tips","Dicas do Windows","Microsoft.Getstarted"),
        new("To Do","Sincronize as listas primeiro","Microsoft.Todos"),
        new("Voice Recorder","Salve gravações locais","Microsoft.WindowsSoundRecorder"),
        new("Wallet","Carteira digital","Microsoft.Wallet"),
        new("Weather","Previsão do tempo","Microsoft.BingWeather"),
        new("Windows Terminal","Terminal moderno. CMD e PowerShell continuam disponíveis","Microsoft.WindowsTerminal"),
        new("Xbox Apps","Pode afetar jogos e Game Pass. Preserva serviços e identidade","Microsoft.GamingApp Microsoft.XboxApp Microsoft.XboxGamingOverlay Microsoft.XboxGameOverlay Microsoft.XboxSpeechToTextOverlay"),
        new("Your Phone / Phone Link","Notificações e chamadas do celular","Microsoft.YourPhone"),
        new("Windows Hello Facial","Confirme outro método de entrada para cada conta","", "ms-settings:signinoptions"),
        new("Handwriting · todos os idiomas","Reconhecimento de escrita à mão","cap:Language.Handwriting"),
        new("Speech · todos os idiomas","Reconhecimento de fala. Verifique recursos de acessibilidade","cap:Language.Speech"),
        new("Internet Explorer","Verifique dependências de aplicativos antigos","feature:Internet-Explorer-Optional-amd64",Features),
        new("Math Input Panel","Entrada matemática","cap:MathRecognizer"),
        new("Media Features","Revisão manual necessária. Pode afetar Câmera, Fotos e o Player moderno","",Features),
        new("OneSync","Sincronização de contatos e email","cap:OneCoreUAP.OneSync"),
        new("OpenSSH Client","Remove o cliente SSH. Verifique Git e acesso remoto","cap:OpenSSH.Client"),
        new("PowerShell 2.0","Motor legado, preserva o PowerShell atual","feature:MicrosoftWindowsPowerShellV2Root"),
        new("PowerShell ISE","Ambiente de edição de scripts","cap:Microsoft.Windows.PowerShell.ISE"),
        new("Recall","Recurso e instantâneos locais. A remoção pode apagar dados","feature:Recall","ms-settings:privacy-snapshots"),
        new("Remote Desktop Client","Revise o acesso remoto antes de remover","Microsoft.RemoteDesktop",Programs),
        new("Steps Recorder","Gravação de etapas","cap:App.StepsRecorder"),
        new("Windows Media Player clássico","Preservar o player moderno","cap:Media.WindowsMediaPlayer"),
        new("WordPad","Editor legado","cap:Microsoft.Windows.WordPad"),
        new("Microsoft Edge","Apenas pela desinstalação oficial disponível no Windows. Preserve o WebView2 e os dados","",Programs)
    ];
    public static IEnumerable<string> Resolve(AppItem item, Inventory inv)
    {
        if (inv.PreviewOnly) yield break;
        foreach (var id in item.Ids)
        {
            if (id.StartsWith("cap:") || id.StartsWith("feature:"))
            {
                foreach (var option in inv.Optional.Where(n => n.Split('~')[0].Equals(id, StringComparison.OrdinalIgnoreCase)))
                    yield return option;
            }
            else if (Has(inv.Current, id) || Has(inv.Future, id))
            {
                if (!Has(inv.Blocked, id) && !Has(inv.Unknown, id)) yield return id;
            }
        }
    }
    static bool Has(string[]? list, string id) => list?.Contains(id, StringComparer.OrdinalIgnoreCase) == true;
    static bool Desktop(AppItem item, Inventory inv)
    {
        bool Product(string name) => inv.Products.Any(p => p.Equals(name, StringComparison.OrdinalIgnoreCase) ||
            p.StartsWith(name + " ", StringComparison.OrdinalIgnoreCase));
        return item.Name switch
        {
            "Microsoft Edge" => Product("Microsoft Edge"),
            "OneDrive" => Product("Microsoft OneDrive"),
            "Teams" => Product("Microsoft Teams"),
            "OneNote" => Product("Microsoft OneNote"),
            "Office 365 completo" => Product("Microsoft 365") || Product("Microsoft Office") || Product("Microsoft Word") || Product("Microsoft Excel") || Product("Microsoft PowerPoint"),
            "Family" => Has(inv.Current, "MicrosoftCorporationII.MicrosoftFamily"),
            "Windows Hello Facial" => inv.Optional.Any(x => x.StartsWith("cap:Hello.Face", StringComparison.OrdinalIgnoreCase)),
            "Media Features" => Has(inv.Optional, "feature:MediaPlayback"),
            _ => false
        };
    }
    public static AppState Inspect(AppItem item, Inventory? inv)
    {
        if (inv == null) return new("Não consultado", "—");
        bool admin = inv.Scope == "contas atuais";
        bool installed = item.Ids.Any(id => Has(inv.Current, id));
        if (inv.PreviewOnly) return installed ? new("Instalado", "verificando permissões", true) : new("Verificando…", "—");
        bool future = item.Ids.Any(id => Has(inv.Future, id));
        bool desktop = Desktop(item, inv);
        bool component = Resolve(item, inv).Any(id => id.Contains(':'));
        bool blocked = item.Ids.Any(id => Has(inv.Blocked, id) && (Has(inv.Current, id) || Has(inv.Future, id)));
        bool unknown = item.Ids.Any(id => Has(inv.Unknown, id));
        bool canRemove = Resolve(item, inv).Any() && !blocked && !unknown;
        var scope = new List<string>();
        if (installed) scope.Add(inv.Scope);
        if (future) scope.Add("novas contas");
        if (component) scope.Add("computador");
        if (desktop) scope.Add("revisão manual");
        var where = string.Join(" + ", scope);
        if (blocked) return new(installed ? "Instalado · protegido" : "Protegido", where, installed);
        if (unknown) return new("A confirmar", "registro incompleto");
        if (installed || component || desktop) return new(component && !installed ? "Ativo" : canRemove ? "Instalado" : "Instalado · manual", where, true, canRemove);
        if (future) return new("Só para novas contas", "instalação padrão", false, canRemove);
        if (!admin && (item.Ids.Any(id => id.Contains(':')) || item.Name is "Windows Hello Facial" or "Media Features"))
            return new("Não verificado", "requer administrador");
        if (item.Guide != null && item.Name is not ("Windows Hello Facial" or "Media Features" or "Family"))
            return new("Não detectado", "conferir em Detalhes");
        return new("Ausente", item.Ids.Any(id => id.Contains(':')) ? "computador" : inv.Scope, Absent: true);
    }
    internal static string Scopes(AppItem item, Inventory inv)
    {
        if (inv.PreviewOnly) return "Verificação em andamento.";
        if (!item.Ids.Any(id => !id.Contains(':'))) return Inspect(item, inv).Scope;
        string State(string[]? ids) => ids == null || item.Ids.Any(id => Has(inv.Unknown, id)) ? "não verificado" :
            item.Ids.Any(id => Has(ids, id)) ? "presente" : "ausente";
        bool admin = inv.Scope == "contas atuais";
        return $"Pacotes · esta conta {State(admin ? inv.Self : inv.Current)} · outras {State(inv.Other)} · novas {State(admin ? inv.Future : null)}";
    }
    internal static string AfterRemoval(AppItem item, Inventory prior, Inventory now)
    {
        var remaining = Inspect(item, now);
        var outcome = !Resolve(item, prior).Any() ? "Revisão manual" :
            remaining.Present || Resolve(item, now).Any() || remaining.Presence.Contains("Protegido") ? "Remoção parcial ou pendente" :
            remaining.Absent ? "Ausência confirmada" : "Confira manualmente";
        return item.Name + " · " + outcome + " · " + Scopes(item, now);
    }
    public static string Status(AppItem item, Inventory inv)
    {
        var state = Inspect(item, inv);
        return state.Presence + " · " + state.Scope;
    }
    public static IEnumerable<AppItem> Bulk(Inventory inv) => All.Where(x => x.Default && Inspect(x, inv) is { Present: true, Selectable: true });
}
