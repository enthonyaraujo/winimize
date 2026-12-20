namespace Winimize;

// Verification is read-only. Null means that the startup mode wasn't modified.
internal record DeliveryCheck(string? ExpectedStart, bool CheckPolicy, bool RestorePolicy);

internal static class Delivery
{
    internal const string ServiceId = "legacy.service.DoSvc";
    internal static readonly Setting Service = LegacyCatalog.Items.Single(x=>x.Setting.Id==ServiceId).Setting;
    internal static bool RefusedThisBoot(DateTime? time) =>
        time.HasValue && time<=DateTime.UtcNow && time>=DateTime.UtcNow.AddMilliseconds(-Environment.TickCount64);
    internal static readonly LegacyItem Policy = new(
        new Setting("legacy.delivery.noPeers","DoSvc · desativar compartilhamento P2P",
            @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization","DODownloadMode",Value.Dword(0),
            "O serviço continua disponível para downloads HTTP. A política desliga as trocas com outros computadores."),
        true,"Rede","Winimize",true,true);

    internal static bool Relevant(Setting s) => s==Policy.Setting || s.Id==ServiceId;

    internal static string Notice(Preview plan)
    {
        var changes = plan.Changes.Where(c=>Relevant(c.Item) && c.From!=c.To).ToArray();
        if (changes.Length==0) return "";
        string text = changes.Any(c=>c.Restore) ? "DoSvc · recuperar a configuração anterior registrada pelo Máximo." :
            changes.Any(c=>c.Item==Service) ? "DoSvc · tentar desativar o início pelo Windows. Isso pode afetar downloads da Store e do Windows Update." :
            "DoSvc · o serviço será mantido. A alternativa desativa somente o compartilhamento P2P entre computadores.";
        return text+" A verificação após reiniciar é somente de leitura.\r\n\r\n";
    }

    internal static void AddPolicy(Preview plan,Planner writer,History journal,bool enable,Guid owner)
    {
        var setting = Policy.Setting;
        bool owned = owner!=Guid.Empty && journal.Changes.GetValueOrDefault(setting.Id)?.MaximumId==owner;
        bool protectedService = plan.Decisions.GetValueOrDefault(Service.Id)?.Kind==ActionKind.Protected;
        if (!owned && !(enable && protectedService)) return;
        // A separate, reviewed change. Never replace an existing policy or assume ownership of it.
        plan.Include(writer.Plan([setting],new HashSet<string>{setting.Id},!enable));
    }

    internal static DeliveryCheck? ForVerification(Preview plan,Preview after)
    {
        bool Confirmed(Change c) => c.Restore ? !after.Decisions.ContainsKey(c.Item.Id) :
            after.Decisions.GetValueOrDefault(c.Item.Id)?.Kind==ActionKind.Already;
        var changes = plan.Changes.Where(c=>Relevant(c.Item) && c.From!=c.To && Confirmed(c)).ToArray();
        var start = changes.FirstOrDefault(c=>c.Item==Service);
        var policy = changes.FirstOrDefault(c=>c.Item==Policy.Setting);
        if (start==null && policy==null) return null;
        return new(start?.To?.Data,policy!=null,policy?.Restore==true);
    }

    internal static DeliveryCheck Merge(DeliveryCheck previous, DeliveryCheck? latest) =>
        latest==null ? previous : new(latest.ExpectedStart ?? previous.ExpectedStart,
            latest.CheckPolicy || previous.CheckPolicy, latest.CheckPolicy ? latest.RestorePolicy : previous.RestorePolicy);

    // On return from the separate administrative window, confirm any individual
    // restoration before updating the original user's read-only logon check.
    internal static DeliveryCheck? IndividualRestore(Preview before,Preview after,IValues source)
    {
        var restored = before.Changes.Where(c=>c.Restore && Relevant(c.Item) && c.From!=c.To &&
            !after.Decisions.ContainsKey(c.Item.Id) && source.Get(c.Item)==c.To).ToList();
        return ForVerification(new Preview(restored,[]),after);
    }

    internal static string Describe(DeliveryCheck check,Value? start,uint state,Value? policy)
    {
        static string Mode(string? data) => data switch
        {
            "2" => "automático", "3" => "manual", "4" => "desativado", _ => "indisponível"
        };
        string status = state switch
        {
            1 => "parado", 4 => "em execução", 7 => "pausado", 2 or 3 or 5 or 6 => "em transição", _ => "indisponível"
        };
        var lines = new List<string> { $"DoSvc · início {Mode(start?.Data)} · serviço {status}." };
        if (check.ExpectedStart is string target)
        {
            if (start!=new Value("DWord",target))
                lines.Add($"O tipo de início diverge do esperado ({Mode(target)}). Confira o serviço. Nenhuma alteração foi repetida.");
            else if (target=="4")
                lines.Add(state==1 ? "Desativação confirmada após reiniciar." :
                    "Início desativado, mas a parada do serviço não foi confirmada.");
            else lines.Add("Tipo de início original restaurado e confirmado.");
        }
        if (check.CheckPolicy)
        {
            bool matches = check.RestorePolicy ? policy==null : policy==Policy.Setting.Target;
            lines.Add(!matches ? "A política de compartilhamento P2P diverge da configuração esperada." :
                check.RestorePolicy ? "Restauração da política de compartilhamento P2P confirmada." :
                "Política sem P2P confirmada no Registro. Essa política permite downloads HTTP e não desativa o serviço.");
            if (!check.RestorePolicy && state==1 && start?.Data is "2" or "3")
                lines.Add("O serviço está parado. Abra Otimização → Máximo para revisar uma nova tentativa de desativação.");
        }
        return string.Join("\r\n",lines);
    }

    internal static string Verify(DeliveryCheck check)
    {
        try
        {
            var values = new LegacyValues(true);
            return Describe(check,values.Get(Service),LegacyServices.DeliveryState(),
                check.CheckPolicy ? values.Get(Policy.Setting) : null);
        }
        catch (Exception ex) { return "DoSvc · verificação indisponível. "+ex.Message; }
    }
}
