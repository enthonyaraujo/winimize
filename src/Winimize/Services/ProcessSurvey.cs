using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Winimize;

internal readonly record struct Lifetime(int Pid, long Start);
internal record Observation(Lifetime Id, string Name, TimeSpan Cpu, long Working, long Private, ulong? Io);
internal record Rate(double Cpu, double? Io);
internal static class ProcessSurvey
{
    [StructLayout(LayoutKind.Sequential)]
    struct IoCounters { public ulong Reads, Writes, Other, BytesRead, BytesWritten, OtherBytes; }
    [DllImport("kernel32.dll")]
    static extern bool GetProcessIoCounters(IntPtr process, out IoCounters counters);

    internal static Rate? Between(Observation prior, Observation now, double seconds, int processors)
    {
        if (prior.Id != now.Id || seconds is <= 0 or > 6 || !double.IsFinite(seconds) ||
            processors < 1 || now.Cpu < prior.Cpu) return null;
        double? io = prior.Io is ulong a && now.Io is ulong b && b >= a ? (b - a) / seconds : null;
        return new(Math.Min(100, 100 * (now.Cpu - prior.Cpu).TotalSeconds / seconds / processors), io);
    }
    static Dictionary<Lifetime, Observation> Snapshot()
    {
        Dictionary<Lifetime, Observation> result = [];
        foreach (var p in Process.GetProcesses())
            using (p) try
            {
                if (p.Id == 0) continue;
                var id = new Lifetime(p.Id, p.StartTime.ToUniversalTime().Ticks);
                ulong? bytes = null;
                try
                {
                    if (GetProcessIoCounters(p.Handle, out var io)) bytes = io.BytesRead + io.BytesWritten;
                }
                catch (System.ComponentModel.Win32Exception) { }
                result[id] = new(id, p.ProcessName, p.TotalProcessorTime, p.WorkingSet64, p.PrivateMemorySize64, bytes);
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
        return result;
    }
    internal static long ReviewThreshold(double totalGiB) =>
        (long)(Math.Clamp(totalGiB * 16, 128, 512) * 1048576);
    public static async Task<string> Measure(bool extended, CancellationToken token, Action<DateTime[]>? peaks = null)
    {
        var meter = new Meter();
        var baseline = meter.Read();
        var threshold = ReviewThreshold(baseline.Total);
        List<Reading> readings = [];
        var prior = Snapshot();
        var stamp = Stopwatch.GetTimestamp();
        Dictionary<Lifetime,List<Rate>> samples = [];
        for (int n = 0; n < (extended ? 30 : 1); n++)
        {
            await Task.Delay(extended ? 1000 : 2200, token);
            readings.Add(meter.Read());
            var now = Snapshot();
            var end = Stopwatch.GetTimestamp();
            foreach (var (id, row) in now)
            {
                if (!prior.TryGetValue(id, out var old) ||
                    Between(old, row, Stopwatch.GetElapsedTime(stamp, end).TotalSeconds, Environment.ProcessorCount) is not Rate rate) continue;
                if (!samples.TryGetValue(id, out var rates)) samples[id] = rates = [];
                rates.Add(rate);
            }
            prior = now;
            stamp = end;
        }
        token.ThrowIfCancellationRequested();
        var rows = samples.Where(x => prior.ContainsKey(x.Key))
            .Select(x => (P: prior[x.Key], Cpu: x.Value.Average(y => y.Cpu),
                Io: x.Value.Average(y => y.Io), Count: x.Value.Count, Peak: x.Value.OrderBy(y => y.Cpu).ElementAt((int)Math.Ceiling(x.Value.Count * .95) - 1).Cpu))
            .OrderByDescending(x => x.Cpu).ThenByDescending(x => x.P.Working).ToArray();
        List<string> lines = [extended ? "Análise de 30 intervalos · processos ainda ativos" : "Prévia de 2,2 s · confirme picos na análise longa"];
        if (rows.Length == 0) return "Sem intervalos válidos. Tente novamente.";
        bool active(params string[] names) => rows.Any(x => names.Contains(x.P.Name, StringComparer.OrdinalIgnoreCase)
            && x.Count >= 24 && (x.Cpu >= .5 || x.Io >= 262144 || x.P.Working >= threshold));
        if (extended)
        {
            var median = Summary.From(readings.Select(x => x.Cpu))?.Median;
            var events = readings.Where(x => x.Cpu >= median + 10).Select(x => x.Time.ToUniversalTime()).ToArray();
            peaks?.Invoke(events);
            if (events.Length != 0)
                lines.Add($"{events.Length} leituras de CPU pelo menos 10 p.p. acima da mediana. Consulte a auditoria para conferir tarefas próximas.");
            double usage = readings.Average(x => x.Used);
            lines.Add($"{usage:0.0} de {baseline.Total:0.0} GiB usados em média · {readings.Average(x => x.Processes):0} processos · CPU {readings.Average(x => x.Cpu):0.#}%.");
            lines.Add(usage > baseline.Total * .8
                ? "Pouca margem de memória nesta amostra. Priorize programas residentes opcionais e abas inativas."
                : "Há margem de memória nesta amostra. Revise primeiro a atividade recorrente de CPU e E/S.");
            lines.Add($"Critério de revisão · pelo menos 24 leituras e CPU média de 0,5%, E/S de 256 KiB/s ou RAM residente de {threshold / 1048576} MiB. Não há seleção automática.");
            var residents = rows.Where(x => x.Count >= 24 && x.P.Working >= threshold && x.P.Id.Pid != Environment.ProcessId)
                .OrderByDescending(x => x.P.Working).Take(5).Select(x => $"{x.P.Name} ({x.P.Working / 1048576} MiB)");
            if (residents.Any()) lines.Add("Maiores processos residentes · " + string.Join(", ", residents));
            if (active("Copilot","Microsoft.MicrosoftOfficeHub","Clipchamp","olk","PhoneExperienceHost","ms-teams"))
                lines.Add("Aplicativos com atividade observada. Confira as permissões disponíveis em Otimização → Personalizado. Limitar comunicação pode interromper avisos.");
            if (active("msedge","chrome")) lines.Add("Navegador entre os processos ativos. Revise guias inativas e exceções para chamadas e mensagens.");
            if (active("SearchIndexer","SearchProtocolHost","SearchFilterHost")) lines.Add("Pesquisa ativa. Se persistir após a indexação inicial, revise pastas de compilação em Pesquisa do Windows. O modo Clássico pode reduzir a cobertura.");
            if (active("OneDrive")) lines.Add("OneDrive ativo. Aguarde a sincronização. Rever pastas pode retirar cópias locais. Confirme o envio e o acesso na nuvem.");
            if (active("VmmemWSL")) lines.Add("WSL em uso. Quando sua carga terminar, repita e consulte a recuperação de cache em WSL 2 e Microsoft Defender.");
            if (active("MsMpEng")) lines.Add("Defender ativo. Se coincidir com lentidão, consulte o analisador oficial. Preserve a proteção.");
            if (active("Discord","Spotify","Slack","Teams","ms-teams","steam","Telegram","EpicGamesLauncher"))
                lines.Add("Há clientes opcionais ativos. Verifique a seção Inicialização e revise a reabertura da sessão em Otimização.");
        }
        lines.Add("Sugestões por nome são pistas, sem identificação garantida. Nenhum processo foi encerrado.");
        lines.Add("CPU média · RAM residente / memória privada comprometida · E/S (inclui operações fora do disco). Memória compartilhada não deve ser somada.");
        foreach (var x in rows)
        {
            var p95 = x.Count >= 24 ? $" · P95 {x.Peak:0.0}%" : "";
            var rate = x.Io is double b ? $"{b / 1024:0.#} KiB/s" : "E/S —";
            lines.Add($"{x.P.Name} ({x.P.Id.Pid}) · {x.Cpu:0.0}%{p95} · {x.P.Working / 1048576d:0} / {x.P.Private / 1048576d:0} MiB · {rate} · n={x.Count}");
        }
        return string.Join("\r\n", lines);
    }
}
