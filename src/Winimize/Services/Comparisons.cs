using System.Text.Json;

namespace Winimize;

internal record Comparison(DateTime At, Reading Before, Reading After, string Result, Pending? Source = null);
internal static partial class Reports
{
    const string Archive = "comparacoes.json";
    internal static Comparison[] History => Local.Read<Comparison[]>(Archive) ?? [];
    internal static string Export(Comparison[] rows) =>
        JsonSerializer.Serialize(rows.Select(x => new { x.At, x.Before, x.After }), new JsonSerializerOptions { WriteIndented = true });
    internal static string Conclusion(Reading a, Reading b)
    {
        if (!a.Stable || !b.Stable || a.Interactive != b.Interactive || a.Interactive == null ||
            a.Total != b.Total || a.CollectorMiB == null || b.CollectorMiB == null ||
            a.CpuWindow is not { Count: >= 9 } cpu || b.CpuWindow is not { Count: >= 9 } other ||
            a.RamWindow is not { Count: >= 9 } ram || b.RamWindow is not { Count: >= 9 } next)
            return "Inconclusivo · carga instável, interface diferente ou dados insuficientes.";
        static string Direction(Summary x, Summary y, double margin) =>
            y.Max + margin < x.Min ? "menor" : x.Max + margin < y.Min ? "maior" : "sem diferença detectável";
        double noise = Math.Abs(a.CollectorMiB.Value - b.CollectorMiB.Value) / 1024;
        return $"Observação · CPU {Direction(cpu, other, 0)} · RAM usada {Direction(ram, next, noise)}.";
    }
    internal static string Describe(Reading a, Reading b)
    {
        string Window(Summary? value, string unit) => value is Summary s
            ? $"n={s.Count} · mediana {s.Median:0.##} {unit} · intervalo {s.Min:0.##}–{s.Max:0.##}" : "—";
        static string State(bool? present) => present switch { true => "ativo", false => "inativo ou parcial", _ => "indisponível" };
        static string Cost(Reading v) => v.CollectorMiB == null ? "—" : $"{v.CollectorMiB:0.#} MiB ({(v.Interactive == true ? "janela" : "coletor")})";
        return string.Join("\r\n", Conclusion(a,b),
            $"CPU antes · {Window(a.CpuWindow,"%")}", $"CPU depois · {Window(b.CpuWindow,"%")}",
            $"RAM antes · {Window(a.RamWindow,"GiB")}", $"RAM depois · {Window(b.RamWindow,"GiB")}",
            $"Winimize residente · {Cost(a)} → {Cost(b)}",
            $"Defender e tempo real · {State(a.State?.Defender)} → {State(b.State?.Defender)}",
            $"Firewall (três perfis) · {State(a.State?.Firewall)} → {State(b.State?.Firewall)}");
    }
    internal static bool CanRepeat(Comparison row)
    {
        if (row.Source == null || Waiting != null || row.Source.Account != System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value)
            return false;
        if (DateTime.Now.AddMilliseconds(-Environment.TickCount64) > row.At || DateTime.Now - row.At > TimeSpan.FromHours(12)) return false;
        return File.GetLastWriteTime(Local.FilePath("historico.json")) <= row.At;
    }
    internal static async Task<string> Repeat(Comparison row)
    {
        if (!CanRepeat(row)) throw new InvalidOperationException("Outra alteração ou reinicialização invalidou a comparação.");
        var after = await Meter.Sample();
        if (!CanRepeat(row)) throw new InvalidOperationException("O estado mudou durante a medição.");
        var result = Compare(row.Source!, after);
        if (row.Source!.DeliveryCheck is { } delivery) result = Delivery.Verify(delivery)+"\r\n\r\n"+result;
        try { result += "\r\n\r\n" + await Verify(row.Source!); }
        catch { result += "\r\nVerificação de estado incompleta."; }
        return result;
    }
    static async Task<string> Verify(Pending request)
    {
        if (request.VerifyIds is not { Length: > 0 } ids) return "";
        var lines = new List<string> { "Verificação após o logon" };
        var registry = new UserRegistry();
        var settings = Profiles.Items.Concat(Profiles.BackgroundItems()).ToDictionary(s => s.Id);
        Launch[] entries = [];
        var logon = Logon.Empty;
        if (ids.Any(x => x.StartsWith("startup.")))
        {
            entries = await Scripts.Query<Launch[]>("Startup").ConfigureAwait(false);
            logon = Logon.Read();
        }
        var history = entries.Length > 0 ? Backups.Read() : new History();
        LegacyValues? pc = null, user = null;
        foreach (var id in ids)
        {
            if (request.DeliveryCheck!=null && (id==Delivery.Service.Id || id==Delivery.Policy.Setting.Id)) continue;
            if (id.StartsWith("legacy.") && Maximum.Extras.FirstOrDefault(row=>row.Setting.Id==id) is { } legacy)
            {
                try
                {
                    var source = legacy.Machine ? (pc ??= new(true)) : (user ??= new(false));
                    bool matches = source.Get(legacy.Setting)==legacy.Setting.Target;
                    lines.Add(legacy.Setting.Title+(matches ? " · valor confirmado" : " · configuração diferente"));
                }
                catch { lines.Add(legacy.Setting.Title+" · verificação indisponível"); }
                continue;
            }
            var entry = entries.FirstOrDefault(x => x.Eligible && x.Setting.Id == id);
            var setting = entry?.ActionFor(history) ?? settings.GetValueOrDefault(id);
            if (setting == null) { lines.Add("Alvo ausente ou identidade não confirmada."); continue; }
            bool same = entry == null ? registry.Get(setting) == setting.Target : entry.Enabled == entry.Active(setting.Target);
            lines.Add(setting.Title + (same ? " · valor confirmado" : " · configuração diferente"));
            if (entry == null) continue;
            var observed = logon.At > request.Before.Time && logon.Match(entry, entries) != null;
            lines.Add(observed ? "Processo observado no logon. Revise outras origens." :
                logon.Resident.ContainsKey(entry.Path) ? "Em execução. A origem da abertura é desconhecida." :
                "Sem execução observada agora. A origem no logon não pôde ser confirmada.");
        }
        return string.Join("\r\n", lines);
    }
}
