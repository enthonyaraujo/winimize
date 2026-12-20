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
            var registry = new LegacyValues(machine);
            var journal = registry.Load();
            var targets = Targets(machine,enable,owner,journal);
            writer = new Planner(registry,journal,registry.Save);
            return writer.Plan(targets,targets.Select(x=>x.Id).ToHashSet(),!enable);
        }
        catch (Exception ex)
        {
            var error = new Preview([],[]);
            foreach (var row in Extras.Where(x=>x.Machine==machine))
                error.Record(row.Setting,ActionKind.Skipped,"Histórico indisponível · "+ex.Message);
            return error;
        }
    }

    public static string Signature(Preview plan) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(plan.Changes)));

    public static IEnumerable<Decision> Ordered(Preview plan) =>
        plan.Decisions.Values.Where(d=>!Standard(d.Item)).OrderBy(d=>d.Kind switch
        {
            ActionKind.Apply or ActionKind.Restore => 0,
            ActionKind.Skipped => 1,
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
