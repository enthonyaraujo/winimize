using Winimize;
using System.Xml.Linq;
using System.Reflection;
using System.Globalization;
using System.Diagnostics;
using System.Drawing.Imaging;
internal sealed class Fake : IValues
{
    public Dictionary<string, Value?> Values = new();
    public string? Fail, Blocked;
    public string? ProtectedId;
    public string? DeniedId;
    public bool Protected(Setting item) => item.Id==ProtectedId;
    public HashSet<string> Policies = [];
    public bool Enforced(Setting item) => Policies.Contains(item.Id);
    public int Writes;
    public Value? Get(Setting s) => Values.GetValueOrDefault(s.Id);
    public void Put(Setting s, Value? v) { if (s.Id == Fail) throw new IOException(); if (s.Id==DeniedId) throw new System.ComponentModel.Win32Exception(5); Writes++; Values[s.Id] = v; }
    public string? Block(Setting s) => s.Id == Blocked ? "Protegido" : null;
}
internal static class Test
{
    static int failures;
    static void TestPanelElevation()
    {
        ProcessStartInfo? request = null;
        bool Capture(ProcessStartInfo start) { request = start; return true; }
        bool Unexpected(ProcessStartInfo _) => throw new InvalidOperationException("Elevação inesperada.");
        Check(!Winimize.Program.OpenPanel([],false,Capture) &&
            request is {UseShellExecute:true, Verb:"runas", Arguments:"--painel"} &&
            request.FileName==Environment.ProcessPath && request.WorkingDirectory==AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar),
            "abertura normal pede elevação para o próprio executável antes de exibir o painel");
        Check(Winimize.Program.OpenPanel([],true,Unexpected) && Winimize.Program.OpenPanel(["--painel"],true,Unexpected),
            "painel elevado abre sem um segundo pedido");
        Check(!Winimize.Program.OpenPanel([],false,_=>throw new System.ComponentModel.Win32Exception(1223)),
            "cancelar o UAC encerra a abertura");
        bool rejected = false;
        try { Winimize.Program.OpenPanel(["--painel"],false,Unexpected); }
        catch (UnauthorizedAccessException) { rejected = true; }
        Check(rejected,"parâmetro do painel sem elevação não permite acesso nem causa ciclo");
        Check(!Winimize.Program.OpenPanel(["--relatorio",Guid.NewGuid().ToString("N")],false,Unexpected) &&
            !Winimize.Program.OpenPanel(["--politicas"],false,Unexpected) &&
            !Winimize.Program.OpenPanel(["--painel","extra"],true,Unexpected),
            "relatório, auxiliares e parâmetros inesperados não disparam o painel ou o UAC");
    }
    static void TestDelivery()
    {
        var service = Delivery.Service;
        var policy = Delivery.Policy.Setting;
        var owner = Guid.NewGuid();
        Check(!LegacyServices.Preserve(true,true,true,1) && LegacyServices.Preserve(true,true,true,4) &&
            LegacyServices.Preserve(true,true,true,3) && LegacyServices.Preserve(true,true,true,0) &&
            LegacyServices.Preserve(false,true,true,1) && LegacyServices.Preserve(true,false,true,1),
            "DoSvc protegido só admite tentativa quando parado no Máximo");
        Check(Maximum.Machine(policy) && !Maximum.Standard(policy) &&
            LegacyCatalog.Find(policy with { Path="outro" })==null,"política P2P restrita ao destino autorizado do PC");
        var journal = new History();
        var db = new Fake();
        var engine = new Planner(db,journal,_=>{});
        Preview Plan(bool enable=true)
        {
            var selected = enable || journal.Changes.GetValueOrDefault(service.Id)?.MaximumId==owner;
            var result = engine.Plan(selected ? [service] : [],new HashSet<string>{service.Id},!enable);
            Delivery.AddPolicy(result,engine,journal,enable,owner);
            return result;
        }
        foreach (int original in new[]{2,3})
        {
            db.Values[service.Id]=Value.Dword(original);
            var start = Plan();
            Check(start.Changes.Single().Item==service && Delivery.Notice(start).Contains("desativar"),"tentativa normal do DoSvc · "+original);
            engine.Apply(start,maximumId:owner);
            var check = Delivery.ForVerification(start,Plan())!;
            Check(check.ExpectedStart=="4" && Delivery.Describe(check,Value.Dword(4),1,null).Contains("Desativação confirmada") &&
                !Delivery.Describe(check,Value.Dword(4),4,null).Contains("Desativação confirmada") &&
                Delivery.Describe(check,Value.Dword(3),1,null).Contains("diverge"),"verificação exige início desativado e serviço parado");
            var restore = Plan(false);
            engine.Apply(restore,maximumId:owner);
            var recovery = Delivery.ForVerification(restore,Plan(false))!;
            Check(recovery.ExpectedStart==original.ToString() && db.Values[service.Id]==Value.Dword(original) &&
                Delivery.Describe(recovery,Value.Dword(original),4,null).Contains("restaurado"),"recupera e verifica o início anterior do DoSvc");
        }
        db.ProtectedId=service.Id;
        var fallback = Plan();
        Check(fallback.ProtectedCount==1 && fallback.Changes.Single().Item==policy && Delivery.Notice(fallback).Contains("somente"),
            "DoSvc protegido oferece só a política de compartilhamento");
        engine.Apply(fallback,maximumId:owner);
        var after = Plan();
        var expected = Delivery.ForVerification(fallback,after)!;
        Check(!after.HasWrites && expected is {CheckPolicy:true,ExpectedStart:null,RestorePolicy:false} && db.Values[service.Id]==Value.Dword(3) &&
            db.Values[policy.Id]==Value.Dword(0) && !journal.Changes.ContainsKey(service.Id),"alternativa idempotente sem alterar o serviço");
        Check(Delivery.Describe(expected,Value.Dword(3),4,Value.Dword(0)).Contains("sem P2P confirmada") &&
            Delivery.Describe(expected,Value.Dword(3),1,null).Contains("diverge") &&
            Delivery.Describe(expected,Value.Dword(3),1,Value.Dword(0)).Contains("nova tentativa"),
            "relatório diferencia P2P, divergência e serviço parado");
        var other = new Preview([],[]);
        Delivery.AddPolicy(other,engine,journal,false,Guid.NewGuid());
        Check(!other.HasWrites,"outra conta não recebe a restauração do P2P");
        db.Values[policy.Id]=Value.Dword(1);
        Check(Plan(false).Partial && !Plan(false).HasWrites,"mudança externa da política P2P preservada");
        db.Values[policy.Id]=Value.Dword(0);
        var undo = Plan(false);
        engine.Apply(undo);
        var recoveryCheck = Delivery.ForVerification(undo,Plan(false))!;
        Check(Delivery.IndividualRestore(undo,Plan(false),db)==recoveryCheck &&
            Delivery.IndividualRestore(undo,undo,db)==null,"restauração individual precisa de valor e histórico conferidos");
        Check(Delivery.Merge(new("4",false,false),recoveryCheck)==new DeliveryCheck("4",true,true) &&
            Delivery.Merge(expected,null)==expected && Delivery.Merge(expected,recoveryCheck)==recoveryCheck,
            "verificações do tipo de início e da política são combinadas no mesmo boot");
        Check(db.Values[policy.Id]==null && recoveryCheck.RestorePolicy &&
            Delivery.Describe(recoveryCheck,Value.Dword(3),4,null).Contains("Restauração"),"restaura ausência da política e verifica após logon");
        db.Values[policy.Id]=Value.Dword(0);
        Check(!Plan().HasWrites && !Plan(false).HasWrites && journal.Changes.Count==0,"política anterior sem apropriação");
        Check(LegacyValues.Restriction(policy,true,false,Value.Dword(1))!=null &&
            LegacyValues.Restriction(policy,true,true,null)!=null && LegacyValues.Restriction(policy,false,false,null)!=null,
            "alternativa não sobrescreve políticas divergentes ou gerenciadas nem altera HKCU");
        db.Values[policy.Id]=null;
        db.ProtectedId=null;
        db.DeniedId=service.Id;
        var refused = Plan();
        engine.Apply(refused,maximumId:owner);
        var next = Plan();
        Check(Delivery.ForVerification(refused,next)==null && next.Changes.Single().Item==policy && db.Get(policy)==null &&
            !Delivery.RefusedThisBoot(DateTime.UtcNow.AddMilliseconds(-Environment.TickCount64-5000)),
            "acesso negado exige nova revisão para P2P e não agenda sucesso indevido");
        var pending = new Pending("delivery",new Reading(DateTime.Now,null,0,0,0),"",DeliveryCheck:expected,VerifyOnly:true);
        var decoded = System.Text.Json.JsonSerializer.Deserialize<Pending>(System.Text.Json.JsonSerializer.Serialize(pending))!;
        Check(decoded.VerifyOnly && decoded.DeliveryCheck==expected && !Reports.Rebooted(decoded) &&
            Reports.Rebooted(decoded with {Before=decoded.Before with {Time=DateTime.Now.AddMilliseconds(-Environment.TickCount64-5000)}}),
            "verificação sem métricas persiste e aguarda nova inicialização");
    }
    static void TestProtectedService()
    {
        var service = LegacyCatalog.Items.Single(x=>x.Setting.Name=="DoSvc").Setting;
        var original = Value.Dword(3);
        var db = new Fake { ProtectedId=service.Id };
        db.Values[service.Id]=original;
        var journal = new History();
        var engine = new Planner(db,journal,_=>{});
        var desired = new HashSet<string>{service.Id};
        Preview Plan() => engine.Plan([service],desired);
        var protectedPlan = Plan();
        Check(protectedPlan.ProtectedCount==1 && !protectedPlan.Partial && protectedPlan.Changes.Count==0 &&
            Maximum.Details(protectedPlan).Contains(Planner.ProtectionReason),"serviço protegido visível sem pedir elevação ou tentar desativar");
        journal.Changes[service.Id]=new(original,service.Target,Pending:true,MaximumId:Guid.NewGuid());
        var retry = Plan();
        engine.Apply(retry);
        Check(!retry.Partial && retry.ProtectedCount==1 && retry.Changes.Count==0 && db.Writes==0 && db.Values[service.Id]==original,
            "tentativa anterior com acesso negado não causa outra gravação");
        db.Values[service.Id]=service.Target;
        journal.Changes[service.Id]=new(original,service.Target);
        Check(Plan().Decisions[service.Id].Kind==ActionKind.Already,"serviço já configurado continua identificado");
        var undo = engine.Plan([service],new HashSet<string>(),true);
        Check(undo.Partial && !undo.HasWrites,"restauração impedida por proteção continua sinalizada");
        journal.Changes.Clear();
        db.Values[service.Id]=original;
        db.ProtectedId=null;
        var eligible = Plan();
        Check(eligible.HasWrites && eligible.ProtectedCount==0,"DoSvc continua disponível quando o Windows permite");
        var denied = Maximum.MachineResults(eligible,eligible,Maximum.AccessDenied);
        Check(denied.Count==1 && denied[0].Contains("DoSvc") && denied[0].Contains("Acesso negado"),"acesso negado gera uma única falha com motivo");
        Check(Planner.Denied(new System.ComponentModel.Win32Exception(5)) && !Planner.Denied(new System.ComponentModel.Win32Exception(2)),
            "distingue acesso negado de outros erros nativos");
        var generic = Maximum.MachineResults(eligible,eligible,4);
        Check(generic.Count==1 && generic[0].Contains("valor esperado"),"motivo vazio recebe explicação sem duplicar a falha");
        db.ProtectedId=service.Id;
        Check(engine.Apply(eligible).Single().Contains(Planner.ProtectionReason) && db.Writes==0 && journal.Changes.Count==0,
            "proteção detectada após a prévia impede gravação");
    }
    static void TestMaximum()
    {
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        var history = new History { MaximumId = owner };
        var db = new Fake();
        var planner = new Planner(db,history,_=>{});
        var pc = Maximum.Targets(true,true,owner,history);
        var user = Maximum.Targets(false,true,owner,history);
        var widgets = Profiles.Items.Single(s=>s.Id=="widgets");
        var all = pc.Concat(user).Append(widgets).ToArray();
        Check(all.Length==93 && LegacyCatalog.Items.All(row=>all.Count(s=>
            s.Path.Equals(row.Setting.Path,StringComparison.OrdinalIgnoreCase) && s.Name==row.Setting.Name &&
            s.Target==row.Setting.Target && Maximum.Machine(s)==row.Machine)==1),"Máximo cobre todos os 93 destinos sem duplicar Widgets");
        Check(pc.All(Maximum.Machine) && user.All(Maximum.Account) && Maximum.Standard(widgets),
            "Máximo separa conta, máquina e preferências comuns");
        var manual = pc.First(x=>x.Name=="AllowCloudSearch");
        planner.Apply(planner.Plan([manual],new HashSet<string>{manual.Id}));
        var foreign = pc.First(x=>x.Name=="AllowCortana");
        planner.Apply(planner.Plan([foreign],new HashSet<string>{foreign.Id}),maximumId:other);
        var before = pc.First(x=>x.Name=="EnableActivityFeed");
        db.Values[before.Id] = before.Target;
        var desired = pc.Concat(user).Select(x=>x.Id).ToHashSet();
        var plan = planner.Plan(user,desired);
        var machine = planner.Plan(pc,desired);
        plan.Include(machine);
        Check(Maximum.Signature(machine)==Maximum.Signature(plan.Filter(Maximum.Machine)) &&
            Maximum.Signature(machine)!=Maximum.Signature(plan.Filter(Maximum.Account)),
            "assinatura da revisão elevada contém apenas as alterações do computador");
        Check(Maximum.Ordered(plan).First().Kind==ActionKind.Apply && Maximum.Ordered(plan).Last().Kind==ActionKind.Already,
            "Máximo mostra mudanças antes dos itens já configurados");
        planner.Apply(plan,maximumId:owner);
        var journal = System.Text.Json.JsonSerializer.Deserialize<History>(System.Text.Json.JsonSerializer.Serialize(history))!;
        var undo = Maximum.Targets(true,false,owner,journal).Concat(Maximum.Targets(false,false,owner,journal)).ToArray();
        Check(undo.Length==desired.Count-3 && !undo.Contains(manual) && !undo.Contains(foreign) && !undo.Contains(before),
            "troca de tipo só seleciona o que o Máximo gravou para a conta");
        Check(Maximum.Targets(true,false,Guid.Empty,journal).Length==0,"histórico antigo não assume a autoria de ajustes manuais");
        var outside = undo.First();
        db.Values[outside.Id] = Value.Dword(99);
        var restore = planner.Plan(undo,new HashSet<string>(),true);
        planner.Apply(restore);
        Check(restore.Partial && db.Values[outside.Id]==Value.Dword(99) && history.Changes.Count==3 &&
            db.Values[manual.Id]==manual.Target && db.Values[foreign.Id]==foreign.Target,
            "restaura o Máximo sem substituir mudanças externas, manuais ou de outras contas");
        var projected = new UserRegistry(machine);
        Check(projected.Enforced(Profiles.Items.Single(s=>s.Id=="edgeStart")) && projected.Enforced(widgets),
            "prévia antecipa políticas do PC antes de gravar preferências da conta");
    }
    static void TestOriginals()
    {
        var rows = LegacyCatalog.Items;
        // A new command in any script needs review even when the number of registry values is unchanged.
        string[] reviewed = [
            "E086341BDB7E377C8A0859C687B2C1B3A254556CAFFFDFE76DD45F8686D87DEE",
            "122837889820E683A210F7B6A542E795E22E0DD5555136B9781DB9BC945FC6FD",
            "2956B62DC050E25EE35DB1BF9694187449CD41510C0F6F18DABCB990D98A08A9"];
        for (int i=0;i<reviewed.Length;i++)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(LegacyCatalog.Read(LegacyCatalog.Files[i]).ReplaceLineEndings("\n"));
            Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))==reviewed[i],
                "comandos revisados · "+LegacyCatalog.Files[i]);
        }
        string bat = LegacyCatalog.Read("Otimizador_Gamer.bat");
        string integral = MaximumLegacy.Commands().ReplaceLineEndings("\n");
        Check(integral.Contains("call :SUB_JOGOS\ncall :SUB_GPEDIT\ncall :SUB_LIMPEZA\nexit /b !failed!") &&
            !integral.Contains(":MENU") && !integral.Contains(":RESTAURAR_TUDO") && !integral.Contains("pause") &&
            !integral.Contains("del /") && !integral.Contains("set /p"),"Integral executa os módulos uma vez sem menu nem exclusão recursiva pelo cmd");
        var original = bat.ReplaceLineEndings("\n").Split("\n:SUB_JOGOS\n")[1].Split("\ndel /f")[0];
        Check(original.Split('\n').Where(x=>x.Trim().Length>0).All(x=>integral.Contains(x)) &&
            integral.Contains("gpupdate /force") && integral.Contains("sc stop") &&
            integral.Contains("TcpAckFrequency") && integral.Contains("TCPNoDelay") && integral.Contains("steamapps") &&
            integral.Contains("powercfg -h off"),"opção 1 preserva comandos de serviços, energia, rede, Steam e diretivas");
        Check(integral.Split('\n').Count(line=>line.StartsWith("if errorlevel 1 set /a failed+="))==5 &&
            integral.Split('\n').Count(line=>line.StartsWith("reg add "))==66,
            "integral monitora o retorno dos cinco comandos e inclui os 66 valores originais");
        var audit = MaximumLegacy.Verify(r=>r.Setting.Target,_=>1);
        Check(audit.Count==1 && audit[0].Contains("93/93"),"auditoria completa em memória");
        audit = MaximumLegacy.Verify(r=>r.Setting.Name=="TaskbarDa" ? null : r.Setting.Target,s=>s.Name=="DoSvc" ? 4u : 1u);
        Check(audit.Count==3 && audit[0].Contains("91/93") && audit.Any(x=>x.Contains("TaskbarDa")) &&
            audit.Any(x=>x.Contains("DoSvc")),"auditoria detecta Widgets ausente e serviço ainda ativo");
        int adds = bat.Split(":RESTAURAR_TUDO")[0].Split('\n').Count(x=>x.StartsWith("reg add "));
        Check(rows.Count(x=>x.Module!="Serviços") == adds && rows.Select(x=>x.Setting.Id).Distinct().Count() == rows.Length, "cobertura de todos os reg add dos módulos do BAT");
        Check(rows.Count(x=>x.Module=="GPEDIT")==47 && rows.Count(x=>x.Source.Contains("PowerShell"))==44,
            "GPEDIT · 47 valores do BAT e 44 do PowerShell");
        Check(LegacyCatalog.Read(LegacyCatalog.Files[2]).Contains("otimizar_gpedit.ps1") && LegacyCatalog.Read("README.md").Contains("Otimizador_Gamer.bat"), "launcher e documentação originais incorporados");
        Check(LegacyCatalog.Services.Length == 27 && ("DoSvc MicrosoftEdgeElevationService edgeupdate edgeupdatem WSearch RmSvc lfsvc").Split(' ').All(name=>LegacyCatalog.Services.Contains(name)) && bat.Contains(LegacyTools.High), "serviços e energia do BAT");
        Check(LegacyTools.Schemes.All(id=>bat.Contains("/setactive "+id)) && LegacyTools.SelectPlan(LegacyTools.Schemes.Reverse())==LegacyTools.Schemes[0]
            && LegacyTools.SelectPlan([LegacyTools.High])==LegacyTools.High && LegacyTools.SelectPlan(["inexistente"])==null,"ordem dos três planos originais e ausência de plano compatível");
        Check(rows.Length==93 && rows.Count(r=>r.Module=="Jogos")==19 && rows.Count(r=>r.Module=="Serviços")==27 &&
            rows.All(x=>LegacyValues.Restriction(x.Setting,x.Machine,false,null)==null && LegacyCatalog.Valid(x.Setting,x.Setting.Target)),
            "93 ajustes individuais com destino e tipo conferidos");
        Check(LegacyCatalog.Services.All(name=>LegacyServices.Check(name,3,false,true)==null) &&
            LegacyServices.Check("desconhecido",3,false,true)!=null && LegacyServices.Check("PhoneSvc",3,false,false)!=null &&
            LegacyServices.Check("MapsBroker",2,true,true)!=null,"27 serviços conhecidos e verificações de compatibilidade");
        Check(rows.Where(x=>x.Setting.Name is "AutoDownload" or "AUOptions" or "LoggingDisabled" or "SvcHostSplitThresholdInKB").All(x=>x.Advanced), "atualizações, logs e isolamento sinalizados");
        Check(OriginalScripts.Sources(OriginalScript.Menu).SequenceEqual(["Otimizador_Gamer.bat"]) &&
            OriginalScripts.Sources(OriginalScript.Policies).SequenceEqual(["executar_otimizar_gpedit.bat","otimizar_gpedit.ps1"]),
            "menu e lançador usam exclusivamente os originais incorporados");
        foreach (var script in Enum.GetValues<OriginalScript>())
        {
            var info = OriginalScripts.StartInfo(script,Environment.SystemDirectory);
            Check(info.FileName==Path.Combine(Environment.SystemDirectory,"cmd.exe") && info.Arguments=="/d /c "+OriginalScripts.Sources(script)[0] &&
                OriginalScripts.Warning(script).Contains("Restaurar itens"),"prévia sem executar · "+script);
        }
        Check(LegacyCatalog.Valid(rows.Single(x=>x.Setting.Name=="NetworkThrottlingIndex").Setting,Value.Dword(10)) &&
            LegacyCatalog.Valid(rows.First(x=>x.Setting.Name=="Flags").Setting,new("String","510")) &&
            LegacyCatalog.Valid(rows.Single(x=>x.Setting.Name=="SFIO Priority").Setting,new("String","Normal")),
            "tipos de dados do BAT e valores anteriores de rede, acessibilidade e prioridade");
        var fake = new Fake();
        var backups = new History();
        var p = new Planner(fake,backups,_=>{});
        var settings = rows.Select(x=>x.Setting).ToArray();
        var ids = settings.Select(x=>x.Id).ToHashSet();
        var keyboard = settings.Single(x=>x.Name=="KeyboardSpeed");
        foreach (var s in rows.Where(x=>x.Module=="Serviços")) fake.Values[s.Setting.Id]=Value.Dword(3);
        var prior = new Value("String","12");
        var edge = settings.Single(x=>x.Name=="StartupBoostEnabled");
        fake.Values[keyboard.Id] = prior;
        fake.Values[edge.Id] = edge.Target;
        Check(LegacyValues.Restriction(edge,true,false,Value.Dword(1))!=null && LegacyValues.Restriction(edge,true,true,null)!=null &&
            LegacyValues.Restriction(edge,false,false,null)!=null && LegacyValues.Restriction(edge with {Path="Outra"},true,false,null)!=null,
            "bloqueia política divergente, gestão externa, escopo errado e caminho forjado");
        Check(!LegacyCatalog.Valid(keyboard,new("String","32")) && !LegacyCatalog.Valid(edge with {Name="outro"},edge.Target),"rejeita valor fora da faixa e nome forjado");
        var plan = p.Plan(settings,ids);
        Check(plan.Changes.Count==settings.Length-1 && fake.Writes==0,"prévia dos originais sem escrita");
        p.Apply(plan);
        Check(!backups.Changes.ContainsKey(edge.Id) && !p.Plan(settings,ids).HasWrites && fake.Values[keyboard.Id]==keyboard.Target, "reaplicação idempotente e política anterior sem posse");
        p.Apply(p.Plan([keyboard],new HashSet<string>(),true));
        Check(fake.Values[keyboard.Id]==prior && backups.Changes.Count==settings.Length-2,"desfazer só o item escolhido preserva as outras opções");
        var changed = settings.Single(x=>x.Name=="LetAppsRunInBackground");
        fake.Values[changed.Id]=Value.Dword(1);
        p.Apply(p.Plan(settings,new HashSet<string>(),true));
        Check(backups.Changes.Count==1 && fake.Values[changed.Id]==Value.Dword(1) && fake.Values[edge.Id]==edge.Target, "restauração preserva mudança externa e política preexistente");
    }
    static void Check(bool ok, string title)
    {
        Console.WriteLine((ok ? "OK " : "FALHA ") + title);
        if (!ok) failures++;
    }
    [STAThread]
    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        TestOriginals();
        TestMaximum();
        TestProtectedService();
        TestDelivery();
        TestPanelElevation();
        var db = new Fake();
        var h = new History();
        var planner = new Planner(db, h, _ => { });
        Setting[] items = Profiles.Items;
        var full = items.Select(x => x.Id).ToHashSet();
        var basic = new HashSet<string> { "edgeStart" };
        var original = Value.Dword(1);
        db.Values["glass"] = original;
        var plan = planner.Plan(items, full);
        Check(plan.Changes.Count == 6 && db.Values.Count == 1 && h.Changes.Count == 0, "prévia sem escrita");
        planner.Apply(plan);
        Check(planner.Plan(items, full).Changes.Count == 0 && h.Changes["glass"].Before == original, "repetição idempotente");
        db.Values["motion"] = new("String", "manual");
        var startup = Profiles.Startup("Spotify", false);
        planner.Apply(planner.Plan([startup], new HashSet<string> { startup.Id }));
        planner.Apply(planner.Plan(items, basic));
        Check(db.Get(items[4]) == original && db.Get(items[0]) == Value.Dword(0) && db.Get(items[3])!.Data == "manual" && db.Get(startup) == startup.Target, "troca preserva ajuste comum, manual e inicialização");
        planner.Apply(planner.Plan(items, full, true));
        Check(db.Get(items[0]) == null && h.Changes.Count == 2, "restaura valor ausente, conserva conflitos");
        db.Values["edgeStart"] = original; db.Blocked = "edgeBg";
        Check(planner.Plan(items, basic).Changes.Count == 0, "política preexistente");
        db.Fail = "widgets";
        planner.Apply(planner.Plan(items, full));
        Check(h.Changes["widgets"].Pending && db.Get(items[4]) == items[4].Target && db.Get(items[1]) == null, "falha parcial e bloqueio");
        db.Fail = null;
        plan = planner.Plan(items, full);
        db.Values["widgets"] = original;
        Check(planner.Apply(plan).Any(x => x.Contains("Falha")) && db.Get(items[2]) == original, "alteração durante revisão");
        Check(Catalog.All.Length == 52 && Catalog.All.Count(x => x.Default) == 51 && !Catalog.All.Last().Default, "51 itens e Edge opcional");
        var inv = new Inventory(["Microsoft.WindowsStore", "Microsoft.Paint", "Microsoft.WindowsCalculator", "Microsoft.Copilot", "Microsoft.WindowsNotepad", "Microsoft.ZuneMusic", "Microsoft.WindowsCamera", "Microsoft.Windows.Photos", "Clipchamp.Clipchamp"], ["Microsoft.WindowsAlarms"], ["cap:Language.Speech~~~pt-BR~0.0.1.0", "cap:Language.SpeechOther"], [], "contas atuais");
        Check(Catalog.All.SelectMany(a => Catalog.Resolve(a, inv)).Count() == 3, "seleção exata de pacotes, proteção dos oito e idioma");
        var copilot = Catalog.All.Single(a => a.Name == "Copilot");
        var clock = Catalog.All.Single(a => a.Name == "Clock");
        var blocked = inv with { Blocked = ["Microsoft.Copilot"] };
        Check(Catalog.Inspect(copilot, null).Selectable == false && Catalog.Inspect(copilot, inv) is { Present: true, Selectable: true }, "estado consultado e instalação confirmada");
        Check(Catalog.Inspect(copilot, blocked) is { Present: true, Selectable: false } && !Catalog.Resolve(copilot, blocked).Any(), "aplicativo protegido fica visível e não removível");
        Check(Catalog.Inspect(clock, inv) is { Present: false, Selectable: true, Absent: false } && !Catalog.Bulk(inv).Contains(clock), "provisionado só para novas contas não entra na seleção em lote");
        Check(Catalog.Inspect(copilot, inv with { Current = [] }) is { Absent: true, Selectable: false } && Catalog.Inspect(copilot, inv with { Unknown = ["Microsoft.Copilot"] }).Selectable == false, "ausente e estado incerto sem seleção");
        Check(Catalog.Inspect(Catalog.All.Last(), inv with { Products = ["Microsoft Edge"] }) is { Present: true, Selectable: false }, "Edge detectado, somente manual");
        var r = new Reading(DateTime.Now, null, 16, 8, 190, 70);
        var report = Reports.Compare(new("id", r, "teste"), r with { Used = 9, Processes = 179 });
        Check(report.Contains("Indisponível") && report.Contains("+1") && report.Contains("-11"), "relatório com aumentos, reduções e campo ausente");
        var d = new Device("Teste", "Teste", "", "12.19.1.30", 28, @"PCI\VEN_8086&DEV_15D7&SUBSYS_225C17AA&REV_01", "Net");
        Check(d.State == "Driver ausente" && (d with { Code = 22 }).State.Contains("Desativado") && Vendors.Page(new("X", "", []), d) == null, "códigos e fabricante desconhecido");
        var offer = new Offer(d.Hardware.Split("&REV_")[0], new Version("12.19.1.37"), new("https://download.lenovo.com/"));
        Check(Vendors.Compare(d with { Code = 0 }, [offer]) == offer && Vendors.Compare(d with { Code = 0, Version = "13.19.0.2" }, [offer]) == null, "comparação entre versões da mesma linha");
        var l = new Launch("X", "Pasta", "sid|dest|A", "Opcional", true, true, "dest");
        Check(!l.Duplicate([l, l with { Key = "sid|dest|B" }]) && l.Duplicate([l, l with { Origin = "Run" }]), "argumentos na detecção de duplicatas");
        var scripts = string.Join("\n", new[] { "Audit", "Drivers", "Hardware", "Health", "Inventory", "RemoveApps", "ServicesCount", "Startup" }.Select(Scripts.Body));
        Check(!new[] { "Add-MpPreference", "Set-MpPreference", "Remove-MpPreference", "Set-NetFirewall", "Stop-Service", "Set-Service", "Disable-ScheduledTask", "Otimizador_Gamer", "otimizar_gpedit" }.Any(name => scripts.Contains(name, StringComparison.OrdinalIgnoreCase)),
            "scripts incorporados sem comandos de alteração do Defender, serviços, firewall ou chamadas legadas");
        Check(!Profiles.Items.Any(i => i.Path.Contains("Defender") || i.Path.Contains("WindowsUpdate") || i.Path.Contains("Firewall")), "perfis sem gravações em políticas de proteção");
        Check(Catalog.All.Single(i => i.Name == "Microsoft Edge").Targets == "" &&
            !Catalog.All.Any(i => i.Targets.Contains("WebView2")), "Edge manual e WebView2 preservado");
        var stopped = new Fake { Fail = "edgeStart" };
        var interrupted = new History();
        var retry = new Planner(stopped, interrupted, _ => { });
        retry.Apply(retry.Plan(items, basic));
        stopped.Fail = null; retry.Apply(retry.Plan(items, basic));
        Check(!interrupted.Changes["edgeStart"].Pending && interrupted.Changes["edgeStart"].Before == null, "retomada após falha de escrita");
        var saved = new Fake();
        var backup = new Planner(saved, new History(), _ => throw new IOException("sem espaço"));
        try { backup.Apply(backup.Plan(items, basic)); } catch (IOException) { }
        Check(saved.Values.Count == 0, "falha de backup impede a escrita");
        Choices();
        NewCoverage();
        if (args.Contains("--measure")) Measure(args.Contains("--soak"));
        if (args.Contains("--ui")) Screens();
        SynchronizationContext.SetSynchronizationContext(null);
        if (args.Contains("--startup-readonly"))
        {
            var scanned = Scripts.Query<Launch[]>("Startup").GetAwaiter().GetResult();
            var source = new StartupValues(scanned);
            foreach (var entry in scanned.Where(x => x.Eligible))
                Check(entry.Active(source.Get(entry.Setting)) == entry.Enabled, "leitura de inicialização · " + entry.Origin);
        }
        if (args.Contains("--survey")) Survey().GetAwaiter().GetResult();
        if (args.Contains("--local")) LocalQueries().GetAwaiter().GetResult();
        if (args.Contains("--lenovo"))
        {
            try { Console.WriteLine("Versões comparáveis em catálogo público: " + Vendors.ScanAll(new("LENOVO", "20KH", [d with { Code = 0 }])).GetAwaiter().GetResult().Reports.Sum(x => x.Offers.Count)); }
            catch (Exception e) { Console.WriteLine(e.Message); }
        }
        DriverTests();
        if (args.Contains("--drivers")) DriverQueries().GetAwaiter().GetResult();
        return failures;
    }
    static async Task DriverQueries()
    {
        async Task TestSource(Computer pc, int build = 26100)
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(38));
                var offers = pc.ComputerMaker == "HP" ? await Vendors.HP(pc, build, timeout.Token) : await Vendors.Dell(pc, build, timeout.Token);
                Check(offers.Count > 0, pc.ComputerMaker + " XML oficial · " + offers.Count + " entradas compatíveis");
            }
            catch (Exception e) { Console.WriteLine(e); Check(false, pc.ComputerMaker + " indisponível"); }
        }
        async Task Real()
        {
            var pc = await Scripts.Query<Computer>("Drivers");
            var scan = await Vendors.ScanAll(pc);
            foreach (var item in scan.Reports) Console.WriteLine(item.Name + " " + (item.Error ?? item.Offers.Count + " ofertas"));
            foreach (var dev in pc.Devices)
                if (scan.Best(dev) is Offer o) Console.WriteLine(dev.Name + " " + dev.Version + " -> " + o.Version + " " + o.Source.Host + " " + o.Label);
        }
        async Task Boards()
        {
            var lan = new Device("Realtek PCIe", "Realtek", "Realtek", "1125.21.903.2024", 0, @"PCI\VEN_10EC&DEV_8125&SUBSYS_00000000", "Net");
            var gpu = new Device("AMD Radeon RX 7800 XT", "AMD", "AMD", "32.0.32000.1000", 0, @"PCI\VEN_1002&DEV_747E&SUBSYS_00000000", "Display");
            var scan = await Vendors.ScanAll(new("ASUS", "TUF GAMING B550-PLUS", [lan, gpu]));
            foreach (var result in scan.Reports) Console.WriteLine(result.Name + " · " + (result.Error ?? result.Offers.Count + " versões disponíveis"));
        }
        await Task.WhenAll(Real(), Boards(), TestSource(new("HP", "HP Z4 G4 Workstation", [], "81C5")), TestSource(new("Dell Inc.", "Latitude 5420", [], SystemCode: "0A20")));
    }
    static void DriverTests()
    {
        var missing = new Device("Sem ID", null!, null!, null!, 28, null!, null!);
        var emptyScan = Vendors.ScanAll(new("PC", "Teste", [missing])).GetAwaiter().GetResult();
        Check(missing.Hardware == "" && emptyScan.State(missing) == "Driver ausente", "dispositivo sem código de hardware não interrompe o inventário");
        var source = new Uri("https://www.acer.com/");
        var audio = new Device("Realtek Audio", "Realtek", "Realtek Semiconductor Corp.", "6.0.9826.1", 0, @"INTELAUDIO\FUNC_01&VEN_10EC&DEV_0245&SUBSYS_1025171E&REV_1000", "MEDIA");
        var pc = new Computer("Acer", "Nitro ANV15-51", [audio]);
        string table = "<title>Download Acer Nitro ANV15-51 Drivers</title><tr><td>Audio</td><td>Audio Driver(ALC245)</td><td>Realtek</td><td>2026</td><td>6.0.9900.1</td><td>Windows 11 64-bit</td></tr>";
        Check(Vendors.Acer(pc, 26100, source, table).Count == 1 && Vendors.Acer(pc, 19045, source, table).Count == 0 && Vendors.Acer(pc, 26100, source, table.Replace("ALC245", "ALC256")).Count == 0, "Acer · modelo, Windows e codec");
        var nv = new Device("NVIDIA GeForce RTX 3050 6GB Laptop GPU", "NVIDIA", "NVIDIA", "32.0.16.2147", 0, @"PCI\VEN_10DE&DEV_25AC&SUBSYS_171E1025&REV_A1", "DISPLAY");
        var api = Vendors.NvidiaEndpoint(nv, 26100)!;
        const string data = """{"Success":"1","Request":[{"deviceID":"25AC","osID":"135"}],"IDS":[{"downloadInfo":{"Name":"GeForce Game Ready Driver","OSName":"Windows 11","Version":"621.48","IsWHQL":"1","IsBeta":"0","IsActive":"1","Is64Bit":"1","IsCRD":"0","ID":"123"}}]}""";
        Check(Vendors.Nvidia(nv, 26100, api, data).Single().Version == new Version("32.0.16.2148") && Vendors.Nvidia(nv, 26100, api, data.Replace("25AC", "25AD")).Count == 0, "NVIDIA · código PCI e versão normalizada");
        var wifi = new Device("Intel(R) Wi-Fi 6E AX211 160MHz", "Intel", "Intel", "24.1.0.2", 0, @"PCI\VEN_8086&DEV_1111&SUBSYS_00000000", "Net");
        Check(Vendors.Intel(new("Teste", "", [wifi]), new Uri("https://www.intel.com/"), "<li>Wi-Fi 24.5.0.3 for AX211</li><li>Wi-Fi 24.8.0.1 for AX210</li>").Count == 1, "Intel Wi-Fi · separação de modelos");
        var lan = new Device("Realtek LAN", "Realtek", "Realtek", "1125.21.903.2024", 0, @"PCI\VEN_10EC&DEV_8125&SUBSYS_00000000", "Net");
        Check(Vendors.Asus(new("ASUS", "TUF GAMING B550-PLUS", [lan]), "TUF GAMING B550-PLUS", 26100, new("https://www.asus.com/"), "<title>TUF GAMING B550-PLUS - Support</title><div class='abcfileTitle'>Realtek RTL8125 LAN driver v1125.27.50.919 for Windows 11 64-bit.</div>").Count == 1, "ASUS · correspondência de placa e controlador");
        var amd = nv with { Provider = "AMD", Maker = "AMD", Hardware = @"PCI\VEN_1002&DEV_1234", Name = "AMD Radeon RX 7800 XT" };
        Check(Vendors.AmdEndpoint(amd)?.Host == "www.amd.com" && Vendors.AmdEndpoint(amd with { Name = "AMD Radeon Graphics" }) == null, "AMD · evita GPU ambígua");
        Check(Vendors.Trusted(api) && !Vendors.Trusted(new("https://www.acer.com.example.org/")) && !Vendors.Trusted(new("http://www.acer.com/")) && !Vendors.Trusted(new("https://other@www.acer.com/")) && !Vendors.Trusted(new("https://www.acer.com:444/")), "origens HTTPS e portas permitidas");
        Scan partial = new([new("A", source, x => true, [], "offline"), new("B", source, x => x == audio, Vendors.Acer(pc, 26100, source, table), null)]);
        string generic = "<tr><td>Driver</td><td>" + audio.Hardware + "</td><td>Windows 11 x64</td><td>6.0.9827.1</td></tr>";
        Check(Vendors.TableEntries(generic, source, [audio], 26100).Count == 1 && Vendors.TableEntries(generic.Replace("0245", "0244"), source, [audio], 26100).Count == 0 && Vendors.TableEntries(generic, source, [audio], 19045).Count == 0, "tabelas oficiais · ID exato e Windows");
        Check(Vendors.ModelLink("<a href='https://example.com/support'>Nitro ANV15-51</a>", source, [audio], pc.Model) == null && Vendors.ModelLink("<a href='/support/model'>Nitro ANV15-51</a>", source, [audio], pc.Model)?.Host == "www.acer.com", "vínculo oficial de modelo sem salto de domínio");
        Check(Vendors.TableSources(pc).Any(x => x.Source.Host == "www.realtek.com"), "consulta independente ao fabricante do componente");
        Check(partial.State(audio) == "Atualização disponível" && partial.State(nv) == "Consulta incompleta" && partial.State(audio with { Code = 28 }) == "Driver ausente", "falha isolada da fonte mantém os demais resultados");
    }
    static async Task Survey()
    {
        var clock = Stopwatch.StartNew();
        var preview = AppInventory.Preview();
        Console.WriteLine($"Prévia de aplicativos em {clock.ElapsedMilliseconds} ms · {preview.Current.Length} pacotes");
        clock.Restart();
        var installed = await AppInventory.Current(CancellationToken.None);
        Console.WriteLine($"Permissões confirmadas em {clock.ElapsedMilliseconds} ms");
        Check(installed.Scope == "conta atual" && installed.Current.Length > 0 && !installed.PreviewOnly && !Catalog.Bulk(preview).Any(),"inventário rápido sem remoção pela prévia");
        var quick = await ProcessSurvey.Measure(false, CancellationToken.None);
        Check(quick.Rows.Length > 0 && !quick.Extended, "prévia local por processo");
        using var stop = new CancellationTokenSource(50);
        try { await ProcessSurvey.Measure(true, stop.Token); Check(false,"cancelamento de análise"); }
        catch (OperationCanceledException) { Check(true,"cancelamento de análise"); }
        var extended = await ProcessSurvey.Measure(true, CancellationToken.None);
        Check(extended.Rows.Any(x => x.P95 != null) && extended.Extended,"análise local de 30 intervalos");
        Check(Logon.Read().Resident.Count > 0, "memória dos processos da sessão local");
        Check((await Meter.Sample()).RamWindow?.Count == 10, "coletor comum com dez amostras");
    }
    static async Task LocalQueries()
    {
        foreach (string query in new[] { "Hardware", "Startup", "Drivers", "Inventory", "ServicesCount", "Health", "Audit" })
            try
            {
                var output = await Scripts.Run(query);
                Type? type = query switch { "Hardware" => typeof(Hardware), "Startup" => typeof(Launch[]), "Drivers" => typeof(Computer), "Inventory" => typeof(Inventory), "ServicesCount" => typeof(SystemState), _ => null };
                if (type != null) System.Text.Json.JsonSerializer.Deserialize(output, type);
                Check(output.Length > 0, query);
            }
            catch (Exception e) { Check(false, query + " " + e.Message[..Math.Min(e.Message.Length, 250)]); }
    }
    static void NewCoverage()
    {
        var original = new History { SavedType = "Máximo" };
        byte[] Encode(byte[] bytes) => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new { Protected = bytes });
        var protectedBytes = Backups.Seal(original);
        Check(Backups.Decode(Encode(protectedBytes)).TypeName == "Máximo", "cópia protegida legível nesta conta");
        protectedBytes[^1] ^= 1;
        try { Backups.Decode(Encode(protectedBytes)); Check(false, "integridade da cópia"); }
        catch (System.Security.Cryptography.CryptographicException) { Check(true, "integridade da cópia"); }
        Check(Backups.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new History())).Changes.Count==0, "cópia anterior à proteção");
        Check(ProcessSurvey.ReviewThreshold(8) < ProcessSurvey.ReviewThreshold(32), "recomendação conforme memória física");
        var old = new Observation(new(22, 892), "teste", TimeSpan.FromSeconds(2), 12, 24, 512);
        var current = old with { Cpu = TimeSpan.FromSeconds(3), Io = 1024 };
        Check(ProcessSurvey.Between(old, current, 2, 4) is { Cpu: 12.5, Io: 256 }, "taxa e CPU normalizadas");
        Check(ProcessSurvey.Between(old, current with { Id = new(22, 999) }, 1, 4) == null, "PID reutilizado");
        Check(ProcessSurvey.Between(old, current, 12, 4) == null && ProcessSurvey.Between(current, old, 1, 4) == null, "intervalo interrompido e contador regressivo");
        Check(ProcessSurvey.Between(old, current with { Io = 0 }, 1, 4)?.Io == null, "E/S ausente ao reiniciar contador");
        var r = new Reading(DateTime.Today, 3, 16, 8, 155, 70, new(10,3,2,5), new(10,8,7.9,8.1), 60, true, Stable:true);
        Check(Summary.From([null,2,1,7,4]) is { Count: 4, Median: 3 } && Summary.From([null]) == null, "mediana e valores ausentes");
        Check(Meter.Stable(Enumerable.Repeat(r,10)) && !Meter.Stable(Enumerable.Repeat(r,9).Append(r with { Cpu=55 })), "rejeita amostra instável");
        Check(Reports.Conclusion(r,r).Contains("sem diferença") && Reports.Conclusion(r,r with { Interactive=false }).Contains("Inconclusivo"), "comparação com carga e interface");
        Check(Reports.Conclusion(r,r with { RamWindow=new(10,6,5.9,6.1) }).Contains("menor"), "intervalos de RAM separados");
        Check(Reports.Compare(new Pending("x", r, "ação"), r with { State = new(70, 12, false, true) })
            .Contains("inativo ou parcial"), "estado da proteção após a medição");
        var json = Reports.Export([new(DateTime.Today,r,r,"caminho confidencial")]);
        Check(!json.Contains("confidencial") && json.Contains("CpuWindow"), "exporta somente métricas");
        Check(!Reports.Rebooted(new("n",r with { Time=DateTime.Now },"teste")), "não concluir no mesmo boot");
        static MemoryStream Xml(string content) => new(System.Text.Encoding.UTF8.GetBytes(content));
        var xml = """<StartupData><Process Name="C:\Test.exe"><ParentName>explorer.exe</ParentName><CpuUsage>1100000</CpuUsage><DiskUsage>100</DiskUsage></Process></StartupData>""";
        var logon = new Logon(DateTime.Now,Logon.Parse(Xml(xml)),[]);
        var launch = new Launch("Exemplo","Run","chave","Opcional",true,false,@"C:\Test.exe","Empresa","abc");
        Check(logon.Match(launch,[launch])?.Rank == 3 && logon.Match(launch,[launch,launch]) == null, "logon com origem ambígua");
        foreach (byte flag in new byte[]{0,1,2,3,6,7})
        {
            var bytes = new byte[12]; bytes[0] = flag; bytes[7] = 23;
            var originalState = new Value("Binary",Convert.ToBase64String(bytes));
            var entry = launch with { Enabled = flag % 2 == 0 };
            var registry = new Fake();
            var backup = new History();
            var planner = new Planner(registry, backup, _ => { });
            var toggle = entry.ActionFor(backup);
            registry.Values[toggle.Id] = originalState;
            planner.Apply(planner.Plan([toggle],new HashSet<string>{toggle.Id}));
            Check(Profiles.KnownTarget(toggle) && registry.Writes == 1 && Launch.IsEnabled(registry.Get(toggle)) == !entry.Enabled, $"alternância de inicialização {flag}");
            var updated = entry with { Enabled = !entry.Enabled };
            planner.Apply(planner.Plan([updated.ActionFor(backup)],new HashSet<string>(),true));
            Check(registry.Get(toggle) == originalState && backup.Changes.Count == 0, $"restaura bytes da inicialização {flag}");
        }
        var sources = new[] {"Run","Pasta","Pasta comum","HKLM","WOW6432Node","Tarefa","Pacote","RunOnce HKCU","RunOnce HKLM","RunOnce WOW6432Node"}
            .Select(origin => launch with { Origin = origin, Folder = origin.StartsWith("Pasta"), Enabled = true,
                Source = origin == "Tarefa" ? @"\Teste" : @"Empresa\Login" }).ToArray();
        Check(sources.Select(x=>x.Setting.Id).Distinct().Count()==sources.Length &&
            sources[4].Setting.Path.EndsWith(@"\Run32"), "origens homônimas independentes e Run32");
        var mixed = new Fake();
        var copies = new History();
        var batch = new Planner(mixed,copies,_=>{});
        foreach (var x in sources.Where(x=>x.Setting.Target.Type=="DWord"))
            mixed.Values[x.Setting.Id] = Value.Dword(x.Origin=="Pacote" ? 2 : 1);
        var targets = sources.Select(x=>x.Setting).ToArray();
        batch.Apply(batch.Plan(targets,targets.Select(s=>s.Id).ToHashSet()));
        Check(sources.All(x=>x.Active(mixed.Get(x.Setting))==false),"desativação em lote de origens diferentes");
        batch.Apply(batch.Plan(targets,new HashSet<string>(),true));
        Check(copies.Changes.Count==0 && sources.All(x=>x.Active(mixed.Get(x.Setting))==true),"restauração de todas as origens");
        Check(Launch.IsEnabled(new Value("Binary","AQ==")) == null, "estado inválido não vira desativado");
        Check(!launch.Matches(launch with { Signer="outro" }) && !launch.Matches(launch with { Eligible=false }), "mudança de assinatura e elegibilidade");
        try { Logon.Parse(Xml("<!DOCTYPE StartupData><StartupData/>")); Check(false,"DTD"); }
        catch (System.Xml.XmlException) { Check(true,"XML sem DTD"); }
        Check(Profiles.KnownTarget(launch.Setting) && !Profiles.KnownTarget(launch.Setting with { Path=@"Software\Outra" }) &&
            !Profiles.KnownTarget(Profiles.Items[0] with { Name = "Diferente" }), "destino preso ao catálogo interno");
        var store = new Fake();
        var history = new History();
        var engine = new Planner(store,history,_=>{});
        var item = Profiles.Items[4];
        history.Changes[item.Id] = new(new("String","invalid"),item.Target);
        store.Values[item.Id] = item.Target;
        Check(engine.Plan([item],new HashSet<string>(),true).Partial,"cópia adulterada");
        history.Changes[item.Id] = new(null,item.Target,true);
        engine.Apply(engine.Plan([item],new HashSet<string>{item.Id}));
        Check(!history.Changes[item.Id].Pending && store.Writes == 0, "interrupção após escrita preserva o original");
        engine.Apply(engine.Plan([item],new HashSet<string>(),true));
        Check(store.Get(item)==null && history.Changes.Count == 0,"restauração individual");
        Check(!Planner.Compatible(launch.Setting,new("Binary","AA==")), "formato de inicialização desconhecido");
        var bg = item with { Id = "bg.MSTeams_8wekyb3d8bbwe.Disabled" };
        Check(!Choice.Wants(bg,2,new HashSet<string>(),false) && Choice.Wants(bg,1,new HashSet<string>{bg.Id},false), "novas famílias requerem escolha individual");
        var copilot = Catalog.All.Single(x=>x.Name=="Copilot");
        string[] installed = ["Microsoft.Copilot"];
        Check(!Profiles.KnownTarget(bg) && !Profiles.KnownTarget(launch.Setting with { Target=Value.Dword(1) }),
            "destino e tipo devem coincidir");
        var before = new Inventory(installed,installed,[],[],"contas atuais",Self:installed,Other:[]);
        Check(Catalog.Scopes(copilot,before).Contains("outras ausente") &&
            Catalog.AfterRemoval(copilot,before,before with { Current = [], Self=[] }).Contains("parcial") &&
            Catalog.AfterRemoval(copilot,before,before with { Current = [], Future=[], Self=[] }).Contains("confirmada"), "verificação por escopo");
    }
    static void Choices()
    {
        var db = new Fake { Policies = ["edgeStart", "edgeBg", "widgets"] };
        var h = new History();
        h.Changes["widgets"] = new(null, Value.Dword(0), true);
        var entries = Profiles.Items;
        foreach (var item in entries.Where(x => x.Id is "glass" or "motion")) db.Values[item.Id] = item.Target;
        string? json = null;
        var engine = new Planner(db, h, s => json = System.Text.Json.JsonSerializer.Serialize(s));
        var max = new Choice("Máximo", entries.Where(x => Choice.Wants(x, 2, new HashSet<string>(), false)).Select(x => x.Id).ToArray());
        var preview = engine.Plan(entries, max.Selected.ToHashSet());
        Check(!preview.HasWrites && !preview.Partial && preview.Decisions["widgets"].Kind == ActionKind.Enforced && preview.Decisions["restart"].Kind == ActionKind.Keep, "políticas já atendidas e reabertura independente");
        engine.Apply(preview, max);
        var reopened = System.Text.Json.JsonSerializer.Deserialize<History>(json!)!;
        Check(reopened.Matches(max) && !reopened.Incomplete && db.Writes == 0 && !reopened.Changes.ContainsKey("widgets"), "escolha persiste mesmo sem nova escrita no Windows");
        var device = new Fake();
        var history = new History();
        var first = new Planner(device, history, s => json = System.Text.Json.JsonSerializer.Serialize(s));
        device.Values["glass"] = Value.Dword(0);
        var custom = new Choice("Personalizado", ["glass", "motion", "restart"]);
        first.Apply(first.Plan(entries, custom.Selected.ToHashSet()), custom);
        var restored = System.Text.Json.JsonSerializer.Deserialize<History>(json!)!;
        Check(restored.Matches(custom) && restored.Custom!.ToHashSet().SetEquals(["glass", "motion"]) && restored.Selected!.Contains("restart") && !restored.Changes.ContainsKey("glass"), "personalização salva inclusive se o ajuste já existia");
        var next = new Planner(device, restored, _ => { });
        var pending = next.Plan(entries, restored.Selected!.ToHashSet());
        Check(!pending.HasWrites && !pending.Partial && device.Writes == 2, "reabrir não reaplica nada");
        var conservative = new Choice("Conservador", ["edgeStart", "restart"]);
        var swap = next.Plan(entries, conservative.Selected.ToHashSet());
        Check(swap.Decisions["motion"].Kind == ActionKind.Restore && swap.Decisions["glass"].Kind == ActionKind.Keep && swap.Decisions["restart"].Kind == ActionKind.Already, "troca diferencia restauração e manutenção");
        next.Apply(swap, conservative);
        Check(device.Values["motion"] == null && device.Values["glass"] == Value.Dword(0) && restored.Custom!.Contains("glass"), "troca conserva preferências anteriores e opções personalizadas");
        next.Apply(next.Plan(entries, new HashSet<string>(), true), new Choice("Restaurar", [], true));
        Check(restored.TypeName == null && restored.Selected == null && restored.Changes.Count == 0, "restaurar apaga somente a escolha ativa");
        Check(System.Text.Json.JsonSerializer.Deserialize<History>("""{"Profile":"Personalizável"}""")!.TypeName == "Personalizado", "compatibilidade com versão anterior");
        var interrupted = new History();
        var conflict = new Planner(new Fake { Blocked = "edgeStart" }, interrupted, _ => { });
        conflict.Apply(conflict.Plan(entries, conservative.Selected.ToHashSet()), conservative);
        Check(interrupted.Incomplete, "política conflitante impede indicar aplicação completa");
    }
    static void Measure(bool soak)
    {
        using var f = new MainForm { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new(-8000, -8000), Opacity = 0 };
        using var self = Process.GetCurrentProcess();
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var field = typeof(MainForm).GetField("reading", flags)!;
        void Pump(int ms)
        {
            var time = Stopwatch.StartNew();
            while (time.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(50); }
        }
        void Sample(bool visible)
        {
            self.Refresh();
            var cpu = self.TotalProcessorTime;
            var before = field.GetValue(f);
            var sw = Stopwatch.StartNew();
            Pump(soak ? 60000 : 9500);
            self.Refresh();
            var use = (self.TotalProcessorTime - cpu).TotalSeconds / sw.Elapsed.TotalSeconds / Environment.ProcessorCount * 100;
            Console.WriteLine($"{(visible ? "Painel" : "Minimizado")} · {self.WorkingSet64 / 1048576d:0.0} MiB residentes · CPU {use:0.000}%");
            Check(before != null && (!ReferenceEquals(field.GetValue(f), before)) == visible, "monitor " + (visible ? "ativo" : "pausado"));
        }
        var start = Stopwatch.StartNew();
        f.Show(); Application.DoEvents();
        Console.WriteLine($"Primeira interação do teste em {start.ElapsedMilliseconds} ms");
        Pump(8500);
        Sample(true);
        var counters = (DashboardCounters)typeof(MainForm).GetField("counters", flags)!.GetValue(f)!;
        var hw = (Hardware)typeof(MainForm).GetField("hw", flags)!.GetValue(f)!;
        Console.WriteLine($"Contadores · GPU {counters.Gpu.HasValue} · rede {counters.Transfer.HasValue} · aplicativos {hw.Apps.HasValue} · serviços {hw.Services.HasValue}");
        f.WindowState = FormWindowState.Minimized; Pump(150); Sample(false);
        Check(counters.Gpu == null && counters.Transfer == null, "contadores de GPU e rede pausados");
        f.WindowState = FormWindowState.Normal; Pump(500);
        var timer = (System.Windows.Forms.Timer)typeof(MainForm).GetField("timer", flags)!.GetValue(f)!;
        Check(timer.Enabled && timer.Interval == 3000, "retomada em 3 segundos");
        if (soak)
        {
            var nav = typeof(MainForm).GetMethod("Navigate", flags)!;
            for (int i = 0; i < 20; i++)
            {
                nav.Invoke(f, [4]); Pump(70);
                nav.Invoke(f, [0]); Pump(70);
            }
            self.Refresh();
            Console.WriteLine($"Pico do teste {self.PeakWorkingSet64 / 1048576d:0.0} MiB");
            Check(timer.Enabled && timer == typeof(MainForm).GetField("timer", flags)!.GetValue(f), "vinte alternâncias sem recriar o timer");
        }
        f.Close(); Check(!timer.Enabled, "timer encerrado");
    }
    static void Screens()
    {
        Directory.CreateDirectory("artifacts");
        using var f = new MainForm { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new(-8000, -8000), Opacity = 0 };
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        void Set(string name, object v) => typeof(MainForm).GetField(name, flags)!.SetValue(f, v);
        f.Show(); Application.DoEvents();
        f.SelectTheme("Grafite");
        Set("hw", new Hardware("13th Gen Intel(R) Core(TM) i5-13420H", "16 GB instalados", "NVIDIA GeForce RTX 3050 6GB Laptop GPU", "C: NVMe · 189 GB de 476 GB", "teste", "Nitro ANV15-51", "Microsoft Windows 11 Home", 81, 88));
        Set("reading", new Reading(DateTime.Now, 8, 16, 9.6, 168));
        Set("adapters", new Adapter[] { new("NVIDIA GeForce RTX 3050 6GB Laptop GPU", 6UL << 30, 8UL << 30) });
        Set("free", 189.2d); Set("total", 475.68d);
        var content = (Panel)typeof(MainForm).GetField("canvas", flags)!.GetValue(f)!;
        var rail = (Panel)typeof(MainForm).GetField("rail", flags)!.GetValue(f)!;
        var strip = (LoadingStrip)typeof(MainForm).GetField("loading", flags)!.GetValue(f)!;
        Check(strip.Visible && strip.Width==content.Width && strip.Bottom==content.Top,
            "carregamento do hardware acompanha o painel sem cobrir os cartões");
        var counters = (DashboardCounters)typeof(MainForm).GetField("counters", flags)!.GetValue(f)!;
        typeof(DashboardCounters).GetProperty("Gpu")!.SetValue(counters, 5d);
        typeof(DashboardCounters).GetProperty("Transfer")!.SetValue(counters, 411000d);
        Check(f.Text == "Winimize" && typeof(MainForm).Assembly.GetName().Name == "Winimize", "nome da janela e do assembly");
        Check(Path.GetFileName(Local.ResolveFolder(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()))) == "Winimize", "diretório de nova instalação");
        var initial = f.ClientSize;
        foreach (var (name, tab, mode, light) in new[] { ("painel", 0, 0, false), ("claro", 0, 0, true), ("preto", 0, 0, false), ("maximo", 6, 2, false), ("ajustes", 6, 1, true), ("apps", 3, 1, false), ("diagnostico", 4, 0, false), ("drivers", 2, 0, false), ("inicio", 1, 0, false), ("relatorio", 5, 0, false), ("aparencia", 7, 0, false), ("compacto", 0, 0, false), ("estreito", 0, 0, false) })
        {
            Set("tab", tab); Set("mode", mode); Set("light", light); Set("black", name == "preto"); Set("collapsed", name == "compacto");
            if (name == "estreito") f.ClientSize = new Size(760, 570);
            if (name == "inicio")
            {
                Set("scanned", true);
                Set("launches", new Launch[] { new("Editor", "Run","chave","Ativada",true,false,"teste.exe",Enabled:true), new("Steam","Run","s","Desativada",true,false,"steam.exe",Enabled:false), new("Sistema","HKLM","outra","Somente leitura",false,false,"outro.exe",Enabled:true), new("Tarefa de atualização","Tarefa","sync","Somente leitura",false,false,"service.exe",Enabled:false) });
            }
            if (name == "apps") Set("inventory", new Inventory(["Microsoft.WindowsTerminal", "Microsoft.ScreenSketch", "Microsoft.Copilot"], ["Microsoft.WindowsAlarms"], [], ["Microsoft Edge"], "contas atuais", ["Microsoft.Copilot"]));
            typeof(MainForm).GetMethod("Render", flags)!.Invoke(f, null);
            if (name=="diagnostico")
            {
                Check(!strip.Visible && !strip.Animating,"carregamento oculto fora da página da consulta");
                strip.Motion = true;
                var query = typeof(MainForm).GetMethod("ReadOnlyJob",flags)!;
                Func<CancellationToken,Task> simulateRead = token=>Task.Delay(Timeout.Infinite,token);
                var job = (Task)query.Invoke(f,["Medindo processos · 7 de 30 amostras",simulateRead])!;
                var caption = (Label)typeof(MainForm).GetField("status",flags)!.GetValue(f)!;
                Check(strip.Visible && caption.Padding.Left>0 && strip.AccessibleName==caption.Text,
                    "consulta exibe indicador e mensagem acessível");
                f.WindowState=FormWindowState.Minimized;
                Application.DoEvents();
                Check(!strip.Visible && !strip.Animating,"animação suspensa ao minimizar");
                f.WindowState=FormWindowState.Normal;
                Application.DoEvents();
                Check(strip.Visible,"indicador retorna ao restaurar a janela");
                Check(strip.Animating,"timer ativo na consulta visível");
                strip.SetProgress(7/30f);
                var activityTime = Stopwatch.StartNew();
                while (activityTime.ElapsedMilliseconds<430) { Application.DoEvents(); Thread.Sleep(10); }
                using (var shot = new Bitmap(f.ClientSize.Width,f.ClientSize.Height))
                {
                    f.Controls[0].DrawToBitmap(shot,f.ClientRectangle);
                    shot.Save("artifacts/carregando.png",ImageFormat.Png);
                }
                content.Controls.OfType<Button>().Single(b=>b.Text=="Cancelar consulta").PerformClick();
                while (!job.IsCompleted && activityTime.ElapsedMilliseconds<3000) { Application.DoEvents(); Thread.Sleep(10); }
                Check(job.IsCompletedSuccessfully && !strip.Visible && !strip.Animating,
                    "cancelamento encerra a animação e libera a página");
            }
            if (name == "inicio")
            {
                var grid = content.Controls.OfType<ListView>().Single();
                Check(grid.CheckedItems.Count == 0 && grid.Columns.Count == 6, "inicialização abre sem seleção e mostra impacto");
                Check(grid.Items[0].SubItems[5].Text == "Desativar" && grid.Items[1].SubItems[5].Text == "Ativar", "ações conforme o estado");
                grid.Items[1].Checked = true;
                Check(grid.CheckedItems.Count == 0, "origem não elegível não pode ser marcada");
                var all = content.Controls.OfType<Button>().Single(b=>b.Text=="Marcar todos");
                all.PerformClick();
                Check(grid.CheckedItems.Count==1 && grid.Items[0].Checked, "marcar apenas entradas ativas editáveis");
                all.PerformClick();
                Check(grid.CheckedItems.Count==0,"limpar seleção de inicialização");
            }
            if (name == "apps")
            {
                var grid = content.Controls.OfType<ListView>().Single();
                Check(grid.CheckedItems.Count == 0, "lista abre sem nenhuma seleção");
                var absent = grid.Items.Cast<ListViewItem>().First(x => x.SubItems[1].Text == "Ausente");
                Check(((OptionList)grid).ReadOnlyRows.Contains(absent), "app ausente não exibe caixa de seleção");
                absent.Checked = true;
                Check(!absent.Checked, "interface rejeita marcação de item ausente");
                var protectedRow = grid.Items.Cast<ListViewItem>().First(x => x.SubItems[1].Text.Contains("protegido"));
                protectedRow.Checked = true;
                Check(!protectedRow.Checked, "interface rejeita marcação de item protegido");
                grid.Items[0].Checked = true;
                var picked = (HashSet<AppItem>)typeof(MainForm).GetField("chosen", flags)!.GetValue(f)!;
                Check(grid.Items[0].Checked && picked.Count == 1, "seleção individual de instalado");
                grid.Items[0].Checked = false;
                Check(picked.Count == 0, "desmarcar retira da revisão");
                var actions = content.Controls;
                actions.OfType<Button>().Single(b => b.Text == "Marcar instalados").PerformClick();
                Check(picked.Select(x => x.Name).ToHashSet().SetEquals(["Snipping Tool", "Windows Terminal"]), "marcação em lote apenas de instalados elegíveis");
                actions.OfType<Button>().Single(b => b.Text == "Limpar seleção").PerformClick();
                Check(picked.Count == 0, "limpar seleção");
            }
            if (name == "painel")
            {
                Check(content.Controls.Count == 16 && rail.Controls.Count == 10, "painel com 16 cartões e navegação");
                Check(content.BackColor.R == 39 && f.BackColor.R == 32, "grafite com dois planos");
                Check(content.Controls.Cast<Control>().All(c => c.Right <= content.Width && c.Bottom <= content.Height), "cartões dentro da janela");
            }
            if (name == "compacto" || name == "estreito") Check(rail.Width <= f.LogicalToDeviceUnits(52), "menu recolhido em " + name);
            if (name == "preto") Check(f.BackColor.ToArgb() == Color.Black.ToArgb(), "tema preto puro");
            if (name == "maximo")
            {
                var grid = content.Controls.OfType<OptionList>().Single();
                var delivery = grid.Items.Cast<ListViewItem>().Single(r=>r.Tag is LegacyItem x && x.Setting.Name=="DoSvc");
                Console.WriteLine("DoSvc na prévia · "+delivery.SubItems[1].Text+" · "+delivery.SubItems[2].Text);
                if (Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\DoSvc","LaunchProtected",null) is 2 &&
                    Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\DoSvc","Start",null) is 3 &&
                    LegacyServices.DeliveryState()!=1)
                    Check(delivery.SubItems[1].Text=="Protegido" && delivery.SubItems[2].Text==Planner.ProtectionReason,
                        "DoSvc protegido em início manual é preservado na prévia real");
                var choice = (Choice)typeof(MainForm).GetMethod("CurrentChoice",flags)!.Invoke(f,[false])!;
                Check(grid.Items.Cast<ListViewItem>().Count(row=>row.Tag is LegacyItem x && x!=Delivery.Policy)==92 &&
                    choice.Selected.Contains("widgets") && Maximum.Extras.All(x=>choice.Selected.Contains(x.Setting.Id)),
                    "tela e escolha do Máximo incluem os 93 itens dos scripts");
                Check(content.Controls.OfType<Label>().Any(label=>label.Text.Contains("93 ajustes")),
                    "Máximo avisa sobre serviços e atualizações antes de aplicar");
                var current = (Preview)typeof(MainForm).GetMethod("CurrentPlan",flags)!.Invoke(f,[false])!;
                using var maximum = f.MaximumDialog(current);
                var buttons = maximum.Controls.OfType<SurfacePanel>().Single().Controls.OfType<Button>().ToArray();
                Check(buttons.Any(x=>x.Text=="Integral") && buttons.Any(x=>x.Text=="Só ajustes") &&
                    maximum.ActiveControl?.Text=="Voltar" && maximum.Controls.OfType<TextBox>().Single().Text.Contains("steamapps") &&
                    grid.Items.Cast<ListViewItem>().Count(x=>x.SubItems[1].Text=="Integral")==MaximumLegacy.Actions.Length,
                    "Máximo lista o BAT e exige escolha explícita antes de executar");
            }
            if (name == "ajustes")
            {
                var choice = (Choice)typeof(MainForm).GetMethod("CurrentChoice",flags)!.Invoke(f,[false])!;
                Check(!choice.Selected.Any(id=>id.StartsWith("legacy.")),"Personalizado não aplica os scripts do Máximo");
                var grid = content.Controls.OfType<ListView>().Single();
                var motion = grid.Items[3];
                motion.Checked = true;
                Check(motion.SubItems[1].Text != "Manter", "seleção personalizada atualiza prévia");
                motion.Checked = false;
            }
            using var bmp = new Bitmap(f.ClientSize.Width, f.ClientSize.Height);
            f.Controls[0].DrawToBitmap(bmp, f.ClientRectangle);
            bmp.Save("artifacts/" + name + ".png", ImageFormat.Png);
        }
        Set("tab",8);
        typeof(MainForm).GetMethod("Render",flags)!.Invoke(f,null);
        var originals = content.Controls.OfType<OptionList>().Single();
        Check(originals.Items.Count == LegacyCatalog.Items.Length && originals.CheckedItems.Count == 0,"scripts originais abrem sem seleção");
        foreach (var row in originals.ReadOnlyRows) row.Checked = true;
        Check(originals.CheckedItems.Count == 0,"interface bloqueia itens protegidos e de outra conta");
        var markAll = content.Controls.OfType<Button>().Single(b=>b.Text=="Marcar todos");
        markAll.PerformClick();
        Check(originals.CheckedItems.Count == originals.Items.Count - originals.ReadOnlyRows.Count &&
            originals.CheckedItems.Cast<ListViewItem>().All(r=>!((LegacyItem)r.Tag!).Machine),"marcar todos respeita o escopo da conta");
        markAll.PerformClick();
        Check(originals.CheckedItems.Count==0,"desmarcar todos sem gravação");
        using (var review = f.BuildOriginalDialog())
        {
            var picker = review.Controls.OfType<ComboBox>().Single();
            var launch = review.Controls.OfType<Button>().Single();
            var source = review.Controls.OfType<TextBox>().Single();
            Check(picker.Items.Count==4 && launch.Enabled && source.ReadOnly && source.Text.Contains(":SUB_JOGOS"),
                "prévia inicial mostra o BAT e exige ação explícita");
            picker.SelectedIndex=1;
            Check(source.Text.Contains("Set-RegPolicy") && launch.Enabled,"prévia do PowerShell");
            picker.SelectedIndex=2;
            Check(source.Text.Contains("otimizar_gpedit.ps1") && launch.Enabled,"prévia do lançador original");
            picker.SelectedIndex=3;
            Check(!launch.Enabled,"README disponível apenas para leitura");
        }
        Check(content.Controls.Cast<Control>().Where(c=>c.Visible).All(c=>c.Right<=content.Width && c.Bottom<=content.Height),"scripts cabem na janela estreita");
        using (var bmp = new Bitmap(f.ClientSize.Width,f.ClientSize.Height))
        {
            f.Controls[0].DrawToBitmap(bmp,f.ClientRectangle);
            bmp.Save("artifacts/originais.png",ImageFormat.Png);
        }
        Set("legacyTools",true);
        typeof(MainForm).GetMethod("Render",flags)!.Invoke(f,null);
        Check(content.Controls.OfType<OptionList>().Single().Items.Count >= 14,"ferramentas de energia, limpeza e serviços");
        Set("legacyTools",false);
        using (var admin = new MainForm(machine:true) { ShowInTaskbar=false, StartPosition=FormStartPosition.Manual, Location=new(-8000,-8000), Opacity=0 })
        {
            admin.Show(); Application.DoEvents();
            var canvas = (Panel)typeof(MainForm).GetField("canvas",flags)!.GetValue(admin)!;
            var pc = canvas.Controls.OfType<OptionList>().Single();
            Check(pc.CheckedItems.Count==0 && pc.Items.Count==LegacyCatalog.Items.Count(x=>x.Machine) &&
                pc.Items.Cast<ListViewItem>().All(r=>((LegacyItem)r.Tag!).Machine), "janela de políticas do PC só exibe ajustes de máquina, sem seleção");
            canvas.Controls.OfType<Button>().Single(x=>x.Text=="Serviços").PerformClick();
            Check(pc.SelectedItems.Count==1 && ((LegacyItem)pc.SelectedItems[0].Tag!).Module=="Serviços" && pc.CheckedItems.Count==0,"atalho de serviços não altera a seleção");
            using var snapshot = new Bitmap(admin.ClientSize.Width,admin.ClientSize.Height);
            admin.Controls[0].DrawToBitmap(snapshot,admin.ClientRectangle);
            snapshot.Save("artifacts/servicos.png",ImageFormat.Png);
        }
        Set("tab",4);
        var fakeRows = Enumerable.Range(1,14).Select(i => new ProcessRow(new Observation(new(i,1),
            i switch { 1=>"Editor",2=>"Navegador",3=>"OneDrive",4=>"Explorador",_=>"Processo " + i },
            TimeSpan.Zero,(830L/i)<<20,(620L/i)<<20,null),5d/i,206000d/i,30,8d/i)).ToArray();
        Set("survey",new SurveyResult(fakeRows,true,16,7.2,16,DateTime.Now,["Sugestão de teste"]));
        Set("showSurvey",true);
        typeof(MainForm).GetMethod("Render",flags)!.Invoke(f,null);
        var results = content.Controls.OfType<ListView>().Single();
        Check(results.Items.Count==14 && results.Columns.Count==8 && results.Items[0].Text=="Editor", "diagnóstico em tabela com ordenação inicial por CPU");
        typeof(ListView).GetMethod("OnColumnClick",flags)!.Invoke(results,[new ColumnClickEventArgs(3)]);
        typeof(ListView).GetMethod("OnColumnClick",flags)!.Invoke(results,[new ColumnClickEventArgs(3)]);
        Check(results.Items[0].Text=="Processo 14","ordenação numérica por RAM nos dois sentidos");
        typeof(ListView).GetMethod("OnColumnClick",flags)!.Invoke(results,[new ColumnClickEventArgs(2)]);
        using (var view = new Bitmap(f.ClientSize.Width, f.ClientSize.Height))
        {
            f.Controls[0].DrawToBitmap(view, f.ClientRectangle);
            view.Save("artifacts/consumo.png",ImageFormat.Png);
        }
        Check(content.Controls.Cast<Control>().Where(c=>c.Visible).All(c => c.Right <= content.Width && c.Bottom <= content.Height),"resultado cabe na janela estreita");
        f.ClientSize = initial;
        Application.DoEvents();
        using (var wide = new Bitmap(f.ClientSize.Width, f.ClientSize.Height))
        {
            f.Controls[0].DrawToBitmap(wide, f.ClientRectangle);
            wide.Save("artifacts/consumo-amplo.png",ImageFormat.Png);
        }
        f.ClientSize = new Size(760, 570);
        var navigation = typeof(MainForm).GetMethod("Navigate", flags)!;
        Set("appChecked", DateTime.UtcNow);
        var cached = typeof(MainForm).GetField("inventory",flags)!.GetValue(f);
        var elapsed = Stopwatch.StartNew();
        navigation.Invoke(f,[3]);
        Console.WriteLine($"Reabertura de aplicativos em {elapsed.ElapsedMilliseconds} ms");
        Check(cached != null && typeof(MainForm).GetField("appRead",flags)!.GetValue(f)==null &&
            ReferenceEquals(cached,typeof(MainForm).GetField("inventory",flags)!.GetValue(f)), "retorno a Aplicativos reutiliza o inventário");
        Check(!strip.Visible && !strip.Animating,"inventário em cache não dispara carregamento");
        using (var read = new CancellationTokenSource())
        {
            strip.Motion = false;
            Set("appRead",read);
            typeof(MainForm).GetMethod("Render",flags)!.Invoke(f,null);
            Check(strip.Visible && !strip.Animating && strip.AccessibleName!.Contains("Atualizando"),
                "modo sem movimento mantém a mensagem de atualização em segundo plano");
            Set("appRead", null!);
            strip.Motion = true;
        }
        navigation.Invoke(f, [4]);
        Check(!strip.Visible && !strip.Animating,"navegar para outra aba remove indicador de aplicativos");
        content.Controls.OfType<Button>().Single(x => x.Text == "Analisar por 30 s").PerformClick();
        Application.DoEvents();
        Check(content.Controls.OfType<Button>().Any(x => x.Text == "Cancelar consulta" && x.Enabled), "análise oferece cancelamento");
        var sampleTime = Stopwatch.StartNew();
        while (strip.AccessibleName?.Contains("de 30 amostras")!=true && sampleTime.ElapsedMilliseconds < 5000)
        {
            Application.DoEvents();
            Thread.Sleep(15);
        }
        Check(strip.Visible && strip.AccessibleName!.Contains("de 30 amostras"),"diagnóstico avança ao coletar amostras reais");
        rail.Controls.OfType<Button>().Single(b => b.Text == "Relatório").PerformClick();
        var wait = Stopwatch.StartNew();
        while ((bool)typeof(MainForm).GetField("busy",flags)!.GetValue(f)! && wait.ElapsedMilliseconds < 5000)
        {
            Application.DoEvents();
            Thread.Sleep(15);
        }
        Check(content.Controls.OfType<Button>().Any(x=>x.Text=="Exportar métricas"), "sair de diagnóstico cancela leitura e abre relatório");
        using (var dialog = f.BuildDialog("Remoção permanente · todas as contas", "Exemplo para revisão. A remoção pode apagar dados locais. Confira os itens escolhidos antes de continuar.", "Remover", true))
        {
            dialog.Opacity = 0; dialog.StartPosition = FormStartPosition.Manual; dialog.Location = new(-8000, -8000); dialog.Show();
            var field = dialog.Controls.OfType<Panel>().Single().Controls.OfType<TextBox>().Single();
            var ok = field.Parent!.Controls.OfType<Button>().Single(b => b.Text == "Remover");
            Check(!ok.Enabled && dialog.CancelButton != null, "confirmação protegida e opção de voltar");
            field.Text = "REMOVER"; Check(ok.Enabled, "confirmação explícita");
            field.Text = ""; Check(!ok.Enabled, "limpar confirmação volta a bloquear a remoção");
            using var bmp = new Bitmap(dialog.Width, dialog.Height);
            dialog.DrawToBitmap(bmp, new Rectangle(Point.Empty, dialog.Size));
            bmp.Save("artifacts/confirmacao.png", ImageFormat.Png);
            dialog.Close();
        }
        var toggle = rail.Controls.OfType<Button>().Single(b => b.Text == "Recolher ou expandir menu");
        toggle.PerformClick();
        Check(rail.Width == f.LogicalToDeviceUnits(171), "expansão manual em janela estreita");
        f.ClientSize = initial;
        f.SelectTheme("Windows");
        rail.Controls.OfType<Button>().Single(b => b.Text == "Aparência").PerformClick();
        Check(content.Controls.OfType<Button>().Select(b => b.Text).SequenceEqual(["Windows", "Grafite", "Preto", "Claro"]), "quatro opções de tema");
        Check(content.Controls.OfType<Label>().Any(x => x.Text.Contains("Tema atual · Windows")), "tema do sistema selecionado");
        f.SelectTheme("Grafite");
        rail.Controls.OfType<Button>().Single(b => b.Text == "Otimização").PerformClick();
        Check(content.Controls.OfType<Button>().Any(b => b.AccessibleName == "Conservador"), "navegação até otimização");
        rail.Controls.OfType<Button>().Single(b => b.Text == "Início").PerformClick();
        Check(content.Controls.Count == 16, "retorno ao painel");
        f.Close();
        Console.WriteLine("RAM residente do teste com capturas: " + Process.GetCurrentProcess().WorkingSet64 / 1048576 + " MB");
    }
}
