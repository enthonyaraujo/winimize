namespace Winimize;

internal record Value(string Type, string Data)
{
    public static Value Dword(int number) => new("DWord", number.ToString());
}
internal record Setting(string Id, string Title, string Path, string Name, Value Target, string Impact, bool Separate = false);
internal record Entry(Value? Before, Value Applied, bool Pending = false, Guid Operation = default, bool Restoring = false, Guid MaximumId = default,
    DateTime? DeliveryDeniedUtc = null);
internal record Change(Setting Item, Value? From, Value? To, bool Restore);
internal enum ActionKind { Keep, Apply, Restore, Already, Enforced, Skipped, Protected }
internal record Decision(Setting Item, ActionKind Kind, string Reason);
internal record Preview(List<Change> Changes, List<string> Notes)
{
    public Dictionary<string, Decision> Decisions { get; } = new();
    public bool Partial => Decisions.Values.Any(x => x.Kind == ActionKind.Skipped);
    public int ProtectedCount => Decisions.Values.Count(d=>d.Kind==ActionKind.Protected);
    public bool HasWrites => Changes.Any(c => c.From != c.To);
    public void Include(Preview other)
    {
        Changes.AddRange(other.Changes);
        Notes.AddRange(other.Notes);
        foreach (var pair in other.Decisions) Decisions.Add(pair.Key,pair.Value);
    }
    public Preview Filter(Func<Setting,bool> keep)
    {
        var result = new Preview(Changes.Where(c=>keep(c.Item)).ToList(),[]);
        foreach (var d in Decisions.Values.Where(d=>keep(d.Item))) result.Record(d.Item,d.Kind,d.Reason);
        return result;
    }
    public void Record(Setting item, ActionKind kind, string reason = "")
    {
        Decisions[item.Id] = new(item, kind, reason);
        if (kind is ActionKind.Already or ActionKind.Enforced or ActionKind.Skipped or ActionKind.Protected)
        {
            string note = item.Title + " · " + reason;
            if (!Notes.Contains(note)) Notes.Add(note);
        }
    }
    public string Describe() => string.Join(Environment.NewLine, Changes.Select(c =>
        (c.Restore ? "Restaurar · " : "Aplicar · ") + c.Item.Title + (c.Restore ? "" : "\r\n    " + c.Item.Impact))
        .Concat(Notes.Select(x => "• " + x)));
}
internal interface IValues
{
    Value? Get(Setting item);
    void Put(Setting item, Value? value);
    string? Block(Setting item);
    bool Enforced(Setting item) => false;
    bool Protected(Setting item) => false;
}
internal sealed class Planner(IValues source, History history, Action<History> save)
{
    internal const string ProtectionReason = "Protegido pelo Windows. Tipo de início mantido.";
    internal static bool Denied(Exception ex) => ex is UnauthorizedAccessException or System.Security.SecurityException
        or System.ComponentModel.Win32Exception { NativeErrorCode: 5 };
    static string Error(Exception ex) => Denied(ex) ? "Acesso negado pelo Windows." :
        string.IsNullOrWhiteSpace(ex.Message) ? "O Windows não confirmou a operação." : ex.Message;
    internal static bool Compatible(Setting item, Value? value)
    {
        if (value == null) return true;
        if (value.Type != item.Target.Type) return false;
        if (item.Id.StartsWith("legacy.")) return LegacyCatalog.Valid(item, value);
        if (value.Type == "Binary")
        {
            Span<byte> bytes = stackalloc byte[12];
            return Convert.TryFromBase64String(value.Data, bytes, out var size) && size == 12 &&
                BitConverter.ToUInt32(bytes) is 0 or 1 or 2 or 3 or 6 or 7;
        }
        return value.Data is "0" or "1" || item.Id.StartsWith("startup.package.") && value.Data == "2";
    }
    public Preview Plan(IEnumerable<Setting> items, ISet<string> desired, bool restoreAll = false)
    {
        var result = new Preview([], []);
        foreach (var item in items.DistinctBy(s => s.Id))
        {
            var id = item.Id;
            var old = history.Changes.GetValueOrDefault(id);
            bool wanted = !restoreAll && desired.Contains(id);
            void Note(ActionKind kind, string reason = "") => result.Record(item, kind, reason);
            void ChangeTo(Value? from, Value? to, bool restoring)
            {
                result.Changes.Add(new(item, from, to, restoring));
                Note(restoring ? ActionKind.Restore : ActionKind.Apply);
            }
            try
            {
                if (!wanted && old == null) { Note(ActionKind.Keep); continue; }
                if (history.Changes.ContainsKey(id) && (old == null || old.Applied != item.Target ||
                    !Compatible(item, old.Before) || (id.StartsWith("edge") && old.Before != null)))
                {
                    Note(ActionKind.Skipped, "cópia original inválida para este ajuste");
                    continue;
                }
                var now = source.Get(item);
                // A failed attempt that never changed the value owns nothing to undo.
                bool untouched = old is { Pending: true } && now == old.Before;
                if (source.Enforced(item))
                {
                    if (untouched) result.Changes.Add(new(item, now, now, true));
                    if (wanted) Note(ActionKind.Enforced, "já configurado pela política do computador");
                    else if (untouched) Note(ActionKind.Keep);
                    else Note(ActionKind.Skipped, "a política do computador impede a restauração");
                    continue;
                }
                if (untouched && !wanted) { ChangeTo(now, now, true); continue; }
                if (untouched && wanted && item.Id==Delivery.ServiceId && Delivery.RefusedThisBoot(old!.DeliveryDeniedUtc))
                {
                    Note(ActionKind.Protected,"Acesso negado pelo Windows. Nova tentativa disponível após reiniciar.");
                    continue;
                }
                if (now!=null && (now!=item.Target || !wanted) && source.Protected(item))
                {
                    // A protected target is ineligible. A genuine restoration conflict must stay visible.
                    Note(wanted && (old==null || untouched) ? ActionKind.Protected : ActionKind.Skipped, ProtectionReason);
                    continue;
                }
                if (source.Block(item) is string why) { Note(ActionKind.Skipped, why); continue; }
                if (old != null && !untouched && now != old.Applied)
                {
                    Note(ActionKind.Skipped, "alteração externa preservada");
                    continue;
                }
                if (!wanted) { ChangeTo(now, old!.Before, true); continue; }
                if (now == item.Target && old is { Pending: true })
                {
                    ChangeTo(now, now, false);
                    continue;
                }
                if (!Compatible(item, now)) { Note(ActionKind.Skipped, "formato desconhecido"); continue; }
                if (now == item.Target) { Note(ActionKind.Already, "já configurado"); continue; }
                if (now != null && (now.Type != item.Target.Type || id.StartsWith("edge") && old == null))
                {
                    Note(ActionKind.Skipped, "configuração anterior protegida"); continue;
                }
                ChangeTo(now, item.Target, false);
            }
            catch (Exception e) { Note(ActionKind.Skipped, Error(e)); }
        }
        return result;
    }
    public List<string> Apply(Preview plan, Choice? choice = null, Guid maximumId = default, Action<Exception>? onFailure = null)
    {
        List<string> log = [];
        var operation = Guid.NewGuid();
        foreach (var change in plan.Changes)
        {
            var item = change.Item;
            try
            {
                if (source.Get(item) != change.From)
                    throw new InvalidOperationException("Alteração externa após a revisão");
                if (change.From == change.To && change.Restore)
                {
                    if (history.Changes.TryGetValue(item.Id, out var pending) && pending.Pending && change.From == pending.Before)
                        history.Changes.Remove(item.Id);
                    continue;
                }
                if (change.From!=change.To && source.Protected(item)) throw new IOException(ProtectionReason);
                if (source.Enforced(item) || source.Block(item) != null)
                    throw new InvalidOperationException("A disponibilidade do ajuste mudou desde a revisão");
                if (change.From == change.To)
                {
                    history.Changes[item.Id] = history.Changes[item.Id] with { Pending = false, Restoring = false };
                    save(history);
                    log.Add("Conferido · " + item.Title);
                    continue;
                }
                var prior = history.Changes.GetValueOrDefault(item.Id);
                history.Changes[item.Id] = change.Restore
                    ? prior! with { Pending = true, Restoring = true }
                    : new(change.From, item.Target, true, operation, MaximumId:maximumId);
                try { save(history); }
                catch
                {
                    if (prior == null) history.Changes.Remove(item.Id);
                    else history.Changes[item.Id] = prior;
                    throw;
                }
                if (source.Get(item) != change.From || source.Enforced(item) || source.Block(item) != null)
                    throw new IOException("Estado alterado antes da gravação");
                source.Put(item, change.To);
                if (source.Get(item) != change.To) throw new IOException("Gravação não confirmada");
                if (change.Restore) history.Changes.Remove(item.Id);
                else history.Changes[item.Id] = new(change.From, item.Target, Operation: operation, MaximumId:maximumId);
                save(history);
                log.Add("OK · " + (change.Restore ? "Restaurado · " : "") + item.Title);
            }
            catch (Exception e)
            {
                if (item.Id==Delivery.ServiceId && !change.Restore && Denied(e) &&
                    history.Changes.GetValueOrDefault(item.Id) is { Pending:true } pending && pending.Operation==operation)
                    history.Changes[item.Id]=pending with { DeliveryDeniedUtc=DateTime.UtcNow };
                onFailure?.Invoke(e);
                log.Add("Falha · " + item.Title + " · " + Error(e));
            }
        }
        if (choice != null) history.Remember(choice, plan.Partial || log.Any(s => s.StartsWith("Falha")));
        save(history);
        return log;
    }
}
