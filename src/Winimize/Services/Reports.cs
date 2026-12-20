using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace Winimize;

internal record Pending(string Id, Reading Before, string Plan, bool WinimizeTask = false);
internal static class Reports
{
    const string WaitFile = "aguardando.json", LastFile = "relatorio.json";
    static string TaskName(Pending item) => (item.WinimizeTask ? "Winimize" : "OtimizadorWindows") + "-Relatorio-" + WindowsIdentity.GetCurrent().User!.Value;
    public static string Last => Local.Read<string>(LastFile) ?? "Sem relatório concluído.";
    public static Pending? Waiting => Local.Read<Pending>(WaitFile);
    static string CopyPath(string id) => Local.FilePath("Leitura-" + Guid.ParseExact(id, "N").ToString("N") + ".exe");
    static dynamic Root()
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        service.Connect();
        return service;
    }
    public static string Compare(Pending before, Reading after)
    {
        var a = before.Before;
        string Line(string title, double? from, double? to, string unit, string fmt = "0") =>
            from is null || to is null ? title + " · Indisponível" :
            $"{title}    {from.Value.ToString(fmt)} → {to.Value.ToString(fmt)} {unit}     ({(to - from):+0.##;-0.##;0})";
        return string.Join("\r\n", before.Plan, $"{a.Time:g}  →  {after.Time:g}", "", "Antes → depois  (variação)",
            Line("RAM", a.Used, after.Used, "GB", "0.00"), Line("CPU média", a.Cpu, after.Cpu, "% · variação em p.p.", "0.0"),
            Line("Processos", a.Processes, after.Processes, ""), Line("Serviços ativos", a.Services, after.Services, ""),
            "", "Amostras de dez segundos. Reiniciar, abrir programas e receber atualizações também altera os resultados.");
    }
    public static void Cancel()
    {
        var prior = Waiting;
        if (prior == null) return;
        File.Delete(Local.FilePath(WaitFile));
        try { Root().GetFolder(@"\").DeleteTask(TaskName(prior), 0); } catch (COMException) { }
        var path = CopyPath(prior.Id);
        if (!File.Exists(path)) return;
        if (!string.Equals(path, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
        {
            try { File.Delete(path); } catch (IOException) { }
            return;
        }
        // Only the one-time, non-elevated collector can reach this path.
        var cleanup = Scripts.Command("Wait-Process -Id " + Environment.ProcessId + " -Timeout 600 -ErrorAction SilentlyContinue; Remove-Item -LiteralPath $env:WINOPT_COPY -ErrorAction SilentlyContinue");
        cleanup.Environment["WINOPT_COPY"] = path;
        Process.Start(cleanup)?.Dispose();
    }
    public static void Schedule(Reading before, string title)
    {
        Cancel();
        var item = new Pending(Guid.NewGuid().ToString("N"), before, title, WinimizeTask: true);
        Local.Save(WaitFile, item);
        try
        {
            string path = CopyPath(item.Id);
            File.Copy(Environment.ProcessPath!, path);
            dynamic service = Root(), task = service.NewTask(0);
            var sid = WindowsIdentity.GetCurrent().User!.Value;
            task.RegistrationInfo.Description = "Comparar consumo após a reinicialização e remover a tarefa temporária.";
            task.Principal.UserId = sid;
            task.Principal.LogonType = 3;
            task.Principal.RunLevel = 0;
            task.Settings.DisallowStartIfOnBatteries = false;
            task.Settings.StopIfGoingOnBatteries = false;
            task.Settings.ExecutionTimeLimit = "PT15M";
            task.Settings.DeleteExpiredTaskAfter = "PT1H";
            dynamic trigger = task.Triggers.Create(9);
            trigger.UserId = sid;
            trigger.Delay = "PT2M";
            trigger.EndBoundary = DateTime.Now.AddDays(7).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
            dynamic action = task.Actions.Create(0);
            action.Path = path;
            action.Arguments = "--relatorio " + item.Id;
            service.GetFolder(@"\").RegisterTaskDefinition(TaskName(item), task, 2, sid, null, 3);
        }
        catch { Cancel(); throw; }
    }
    internal static bool Rebooted(Pending p) => DateTime.Now.AddMilliseconds(-Environment.TickCount64) > p.Before.Time;
    public static async Task<string?> Finish(string id)
    {
        var p = Waiting;
        if (p == null || p.Id != id || !Rebooted(p)) return null;
        var result = Compare(p, await Meter.Sample());
        if (Waiting?.Id != id) return null;
        Local.Save(LastFile, result);
        Cancel();
        return result;
    }
}
