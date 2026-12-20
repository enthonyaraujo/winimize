using System.Text.RegularExpressions;
namespace Winimize;

internal record LegacyItem(Setting Setting, bool Machine, string Module, string Source, bool Advanced, bool Policy);

internal static class LegacyCatalog
{
    public static readonly string[] Files = ["Otimizador_Gamer.bat", "otimizar_gpedit.ps1", "executar_otimizar_gpedit.bat", "README.md"];
    public static string Read(string file)
    {
        using var stream = typeof(LegacyCatalog).Assembly.GetManifestResourceStream("Legacy." + file)
            ?? throw new InvalidDataException("Recurso original ausente · " + file);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
    public static readonly string[] Services = Regex.Match(Read(Files[0]), "set \"SERVICES=([^\"]+)\"").Groups[1].Value.Split(' ');
    public static readonly LegacyItem[] Items = Load();
    public static LegacyItem? Find(Setting s) => s==Delivery.Policy.Setting ? Delivery.Policy : Items.FirstOrDefault(x => x.Setting == s);
    public static bool Valid(Setting s, Value v)
    {
        if (Find(s) == null || v.Type != s.Target.Type) return false;
        if (v == s.Target) return true;
        if (LegacyCatalog.Find(s)?.Module == "Serviços") return v.Data is "2" or "3";
        if (s.Name == "Scheduling Category") return v.Data is "Low" or "Medium";
        if (s.Name == "SFIO Priority") return v.Data is "Idle" or "Low" or "Normal";
        if (s.Name is "NetworkThrottlingIndex" or "SvcHostSplitThresholdInKB" or "Flags")
            return uint.TryParse(v.Data, out uint number) && number.ToString() == v.Data;
        if (!int.TryParse(v.Data, out int n) || n.ToString() != v.Data) return false;
        return s.Name switch
        {
            "KeyboardDelay" => n is >= 0 and <= 3,
            "KeyboardSpeed" => n is >= 0 and <= 31,
            "MenuShowDelay" => n is >= 0 and <= 65535,
            "GPU Priority" => n is >= 0 and <= 31,
            "SystemResponsiveness" => n is >= 0 and <= 100,
            "Priority" => n is >= 1 and <= 8,
            _ => n is 0 or 1
        };
    }

    // Original files supply provenance only. Every writable address, type and target is fixed below.
    static LegacyItem[] Load()
    {
        string bat = Read(Files[0]).Split(":RESTAURAR_TUDO", StringSplitOptions.None)[0];
        string ps = Read(Files[1]);
        const string prefix = @"SOFTWARE\Policies\Microsoft\", win = prefix + @"Windows\", search = win + "Windows Search",
            explorer = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer",
            mm = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        List<LegacyItem> rows = [];
        void Add(string path, string name, object target, string title, string effect, bool advanced = false,
            bool user = false, string module = "GPEDIT")
        {
            string hive = user ? "HKCU" : "HKLM";
            string type = target is string ? "REG_SZ" : "REG_DWORD";
            string data = target.ToString()!;
            string command = $"reg add \"{hive}\\{path}\" /v \"{name}\" /t {type} /d " + (target is string ? $"\"{data}\"" : data) + " /f";
            if (!bat.Contains(command, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Comando original divergente · " + name);
            bool script = ps.Contains($"Set-RegPolicy -Path \"{hive}:\\{path}\" " + (char)96 + "\n              -Name \"" + name + "\" -Value " + data + " -Type DWord", StringComparison.OrdinalIgnoreCase);
            var s = new Setting("legacy." + hive + "." + path + "\\" + name, title, path, name,
                new(target is string ? "String" : "DWord", data), effect);
            rows.Add(new(s, !user, module, script ? "BAT + PowerShell" : "BAT", advanced,
                path.Contains(@"\Policies\", StringComparison.OrdinalIgnoreCase)));
        }
        ps = ps.ReplaceLineEndings("\n");
        Add(win+"DataCollection","AllowTelemetry",0,"Minimizar telemetria","O limite de diagnóstico depende da edição do Windows.");
        Add(win+"AppCompat","AITEnable",0,"Limitar telemetria dos apps","Reduz a coleta de uso onde há suporte.");
        Add(win+"AppCompat","DisableEngine",1,"Mecanismo de compatibilidade","Desativar pode impedir a abertura de programas antigos.",true);
        Add(win+"AppCompat","DisablePCA",1,"Assistente de compatibilidade","Desativa a detecção de incompatibilidades de programas.",true);
        Add(win+"AppCompat","DisableInventory",1,"Limitar inventário de apps","Pode reduzir informações sobre compatibilidade.");
        Add(win+"CloudContent","DisableCloudOptimizedContent",1,"Limitar sugestões da nuvem","Depende da edição e da versão do Windows.");
        Add(win+"CloudContent","DisableWindowsConsumerFeatures",1,"Reduzir apps sugeridos","Limita sugestões em edições compatíveis.");
        Add(prefix+"Speech","AllowSpeechModelUpdate",0,"Atualizações de fala","Bloqueia novas versões dos modelos de fala.",true);
        Add(win+"Explorer","ShowRecent",0,"Ocultar arquivos recentes","Chave original do Explorador. Pode ser ignorada.");
        Add(win+"Explorer","ShowFrequent",0,"Ocultar pastas frequentes","Chave original do Explorador. Pode ser ignorada.");
        Add(win+"Explorer","ShowRecommendations",0,"Ocultar sugestões","Chave original do Explorador. Pode ser ignorada.");
        Add(win+"Explorer","HideRecommendedSection",1,"Ocultar recomendações","Disponível apenas em versões compatíveis.");
        foreach (bool user in new[]{false,true})
            Add(explorer,"NoRecentDocsHistory",1,"Limitar histórico de documentos","Interrompe a manutenção da lista de arquivos recentes.",user:user);
        Add(win+"LocationAndSensors","DisableLocation",1,"Localização","Desativa a localização e pode impedir Localizar meu dispositivo.",true);
        Add(win+"LocationAndSensors","DisableSensors",1,"Sensores","Pode interromper rotação, presença e brilho automáticos.",true);
        Add(prefix+"WindowsStore","AutoDownload",2,"Atualizações da Store","Impede atualizações automáticas de apps, inclusive correções.",true);
        Add(prefix+@"MicrosoftEdge\TabPreloader","AllowTabPreloading",0,"Pré-carga de abas antiga","Só se aplica ao Edge original descontinuado.",true);
        Add(prefix+@"MicrosoftEdge\Main","AllowPrelaunch",0,"Pré-início do Edge antigo","Só se aplica ao Edge original descontinuado.",true);
        Add(prefix+"Edge","StartupBoostEnabled",0,"Desligar pré-início do Edge","A primeira abertura pode demorar mais.");
        Add(prefix+"Edge","BackgroundModeEnabled",0,"Limitar Edge em segundo plano","Extensões podem parar ao fechar a janela.");
        Add(search,"AllowCortana",0,"Desativar Cortana","Só afeta versões que ainda integram a assistente.");
        Add(search,"AllowCloudSearch",0,"Limitar pesquisa à máquina","Retira resultados da nuvem, inclusive do OneDrive.");
        Add(search,"EnableDynamicContentInWSB",0,"Ocultar destaques da busca","Reduz conteúdo dinâmico na pesquisa.");
        Add(search,"AllowSearchToUseLocation",0,"Bloquear localização na busca","Resultados podem perder relevância local.");
        Add(search,"AlwaysUseAutoLangDetection",0,"Limitar detecção de idioma","Pode afetar documentos em vários idiomas.");
        Add(search,"PreventIndexingOnBattery",1,"Pausar índice na bateria","Novos arquivos podem demorar para aparecer.");
        Add(search,"DisableWebSearch",1,"Desativar pesquisa na web","A edição do Windows pode ignorar esta política.");
        Add(search,"ConnectedSearchUseWeb",0,"Omitir resultados da web","Limita a busca conectada em versões compatíveis.");
        Add(win+"AppPrivacy","LetAppsRunInBackground",2,"Negar segundo plano aos apps","Afeta todas as contas e pode interromper alertas e sincronização de apps compatíveis.");
        foreach (string name in new[]{"Disabled","LoggingDisabled","DoReport"})
            Add(win+"Windows Error Reporting",name,name=="DoReport"?0:1,"Relatórios · "+name,"Limita relatórios ou registros de erros e dificulta o diagnóstico.",true);
        Add(win+"SettingSync","DisableSettingSync",2,"Desativar sincronização","Preferências deixam de acompanhar a conta.");
        Add(win+"SettingSync","DisableSettingSyncUserOverride",1,"Bloquear mudança de sincronia","Restringe a escolha das demais contas.");
        Add(win+@"WindowsUpdate\AU","NoAutoUpdate",0,"Windows Update automático","Habilita atualizações automáticas conforme as demais políticas.",true);
        Add(win+@"WindowsUpdate\AU","AUOptions",2,"Download de atualizações","Solicita autorização antes de baixar. Pode atrasar correções.",true);
        Add(win+"WindowsUpdate","SetUpdateNotificationLevel",2,"Avisos de atualização","Pode ocultar notificações de atualização e reinício.",true);
        Add(win+"WindowsUpdate","ExcludeWUDriversInQualityUpdate",1,"Drivers pelo Windows Update","Exclui drivers das atualizações de qualidade.",true);
        Add(win+"AdvertisingInfo","DisabledByGroupPolicy",1,"Desativar ID de anúncios","Limita personalização de anúncios.");
        Add(win+"System","EnableActivityFeed",0,"Desativar feed de atividades","Limita a linha do tempo em versões compatíveis.");
        Add(win+"System","AllowCrossDeviceClipboard",0,"Limitar área de transferência","Não sincroniza o conteúdo entre dispositivos.");
        Add(win+"System","PublishUserActivities",0,"Impedir publicação de atividades","Pode afetar a continuidade entre dispositivos.");
        Add(win+"System","UploadUserActivities",0,"Limitar envio de atividades","Desativa o envio do histórico para a nuvem.");
        Add(prefix+"Dsh","AllowNewsAndInterests",0,"Desativar Widgets","Afeta o painel de Widgets no Windows 11.");
        Add(win+"WindowsCopilot","TurnOffWindowsCopilot",1,"Copilot · chave antiga do PC","A diretiva antiga é da conta. O aplicativo atual é tratado em Aplicativos.",true);
        Add(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","TaskbarDa",0,"Atalho de Widgets","Oculta o atalho no Windows 11. Também disponível em Personalizado.",true,true);
        void Game(string path,string key,object value,string title,string effect,bool user=false,bool advanced=false)
            => Add(path,key,value,title,effect,advanced,user,"Jogos");
        Game(@"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling","PowerThrottlingOff",1,"Remover limitação de energia","Pode aumentar consumo, calor e ruído.");
        Game(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers","HwSchMode",2,"Agendamento de GPU (HAGS)","Força o agendamento acelerado. Exige driver e GPU compatíveis.",advanced:true);
        Game(@"Software\Microsoft\GameBar","AllowAutoGameMode",1,"Permitir Modo de Jogo","Permite a ativação automática na conta.",true);
        Game(@"Software\Microsoft\GameBar","AutoGameModeEnabled",1,"Ativar Modo de Jogo","Prioriza o jogo em primeiro plano.",true);
        Game(mm,"NetworkThrottlingIndex",4294967295u,"Limitação de rede","Desativa a limitação global e pode elevar o uso da CPU.",advanced:true);
        Game(mm,"SystemResponsiveness",0,"Reserva de CPU","Zero não elimina a reserva do agendador.",advanced:true);
        Game(mm+@"\Tasks\Games","GPU Priority",8,"Prioridade de GPU","Parâmetro sem uso pelo agendador MMCSS.",advanced:true);
        Game(mm+@"\Tasks\Games","Priority",6,"Prioridade de jogos","Só afeta tarefas MMCSS Games. Com categoria High, o Windows usa 2.");
        Game(mm+@"\Tasks\Games","Scheduling Category","High","Elevar categoria de jogos","Pode prejudicar outras tarefas, inclusive áudio.");
        Game(mm+@"\Tasks\Games","SFIO Priority","High","Prioridade de E/S","Parâmetro sem uso pelo agendador MMCSS.",advanced:true);
        Game(@"System\GameConfigStore","GameDVR_Enabled",0,"Desativar captura de jogos","Afeta gravações desta conta.",true);
        Game(win+"GameDVR","AllowGameDVR",0,"Bloquear gravação de jogos","Afeta captura e transmissão em todas as contas.");
        Game(@"Control Panel\Desktop","MenuShowDelay","0","Abrir menus sem atraso","Submenus aparecem imediatamente.",true);
        foreach (string key in new[]{"StickyKeys","Keyboard Response","ToggleKeys"})
            Game(@"Control Panel\Accessibility\"+key,"Flags",key=="StickyKeys"?"506":key=="ToggleKeys"?"58":"122",key,"Altera as opções de acessibilidade do teclado e seus atalhos.",true,true);
        Game(@"Control Panel\Keyboard","KeyboardDelay","0","Reduzir atraso de repetição","Teclas mantidas pressionadas repetem mais cedo.",true);
        Game(@"Control Panel\Keyboard","KeyboardSpeed","31","Acelerar repetição de teclas","Pode dificultar a digitação.",true);
        Game(@"SYSTEM\CurrentControlSet\Control","SvcHostSplitThresholdInKB",380000000,"Agrupar serviços","Pode reduzir o isolamento entre serviços e ampliar o impacto de falhas.",advanced:true);
        foreach (var name in Services)
        {
            if (!Regex.IsMatch(name, "^[A-Za-z0-9]+$")) throw new InvalidDataException("Nome de serviço inválido.");
            string impact = LegacyServices.Impact(name) ?? throw new InvalidDataException("Serviço desconhecido · " + name);
            var item = new Setting("legacy.service."+name,"Desativar "+name,
                @"SYSTEM\CurrentControlSet\Services\"+name,name,Value.Dword(4),impact);
            rows.Add(new(item,true,"Serviços","BAT",true,false));
        }
        return rows.ToArray();
    }
}
