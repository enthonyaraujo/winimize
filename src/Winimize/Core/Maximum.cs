using System.Security.Cryptography;
using System.Text.Json;

namespace Winimize;

internal static class Maximum
{
    // TaskbarDa already has a backup and a writer in the standard optimization list.
    public static readonly LegacyItem[] Extras = LegacyCatalog.Items.Where(x=>x.Setting.Name!="TaskbarDa").ToArray();
    public static bool Machine(Setting s) => LegacyCatalog.Find(s)?.Machine == true;
    public static bool Account(Setting s) => LegacyCatalog.Find(s)?.Machine == false;
    public static bool Standard(Setting s) => !s.Id.StartsWith("legacy.",StringComparison.Ordinal);
    public static Setting[] Targets(bool machine,bool enable,Guid owner,History journal) =>
        Extras.Where(x=>x.Machine == machine).Select(x=>x.Setting)
            .Where(s=>enable || owner!=Guid.Empty && journal.Changes.GetValueOrDefault(s.Id)?.MaximumId==owner).ToArray();

    public static Preview Scope(bool machine,bool enable,Guid owner,out Planner? writer)
    {
        writer = null;
        if (!enable && owner==Guid.Empty) return new([],[]);
        try
        {
            var registry = new LegacyValues(machine,smartDelivery:machine);
            var journal = registry.Load();
            var targets = Targets(machine,enable,owner,journal);
            writer = new Planner(registry,journal,registry.Save);
            var plan = writer.Plan(targets,targets.Select(x=>x.Id).ToHashSet(),!enable);
            if (machine) Delivery.AddPolicy(plan,writer,journal,enable,owner);
            return plan;
        }
        catch (Exception ex)
        {
            var error = new Preview([],[]);
            foreach (var row in Extras.Where(x=>x.Machine==machine))
                error.Record(row.Setting,ActionKind.Skipped,"Histórico indisponível · "+ex.Message);
            if (machine) error.Record(Delivery.Policy.Setting,ActionKind.Skipped,"Histórico indisponível · "+ex.Message);
            return error;
        }
    }

    public static string Signature(Preview plan) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(plan.Changes)));

    internal const int AccessDenied = 6;
    internal static List<string> MachineResults(Preview reviewed,Preview after,int exitCode)
    {
        var lines = new List<string>();
        bool failed = false;
        foreach (var change in reviewed.Changes)
        {
            var d = after.Decisions.GetValueOrDefault(change.Item.Id);
            bool confirmed = change.Restore ? d==null : d?.Kind==ActionKind.Already;
            if (confirmed)
            {
                lines.Add("OK · PC · "+change.Item.Title);
                continue;
            }
            failed = true;
            string reason = !string.IsNullOrWhiteSpace(d?.Reason) ? d.Reason :
                exitCode==AccessDenied ? "Acesso negado pelo Windows." : "O valor esperado não foi confirmado após a gravação.";
            lines.Add($"Falha · PC · {change.Item.Title} · {reason}");
        }
        if (exitCode!=0 && !failed)
            lines.Add("Falha · os valores conferem, mas a etapa administrativa terminou com erro. Confira o histórico.");
        return lines;
    }

    public static IEnumerable<Decision> Ordered(Preview plan) =>
        plan.Decisions.Values.Where(d=>!Standard(d.Item)).OrderBy(d=>d.Kind switch
        {
            ActionKind.Apply or ActionKind.Restore => 0,
            ActionKind.Skipped or ActionKind.Protected => 1,
            _ => 2
        });

    public static string Details(Preview plan)
    {
        return string.Join("\r\n\r\n",Ordered(plan).Select(d=>
        {
            var row = LegacyCatalog.Find(d.Item)!;
            var change = plan.Changes.FirstOrDefault(c=>c.Item.Id==d.Item.Id);
            string action = change == null ? d.Reason : (change.Restore ? "Restaurar" : "Aplicar") +
                $" · {change.From?.Data ?? "ausente"} → {change.To?.Data ?? "ausente"}";
            return $"{(row.Machine ? "PC" : "Conta")} · {row.Module} · {d.Item.Title}\r\n    {d.Item.Name} · {action}\r\n    {d.Item.Impact}";
        }));
    }
}
