using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace Winimize;

internal enum Maintenance { HighPower, HibernateOff, RestorePower, RestoreHibernate, Dns, RefreshPolicy }
internal static class LegacyTools
{
    internal const string High = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    internal static readonly string[] Schemes = ["804c2055-e7c2-4cd8-8f81-9c94d14153a0",High,"391ed73f-956a-401e-9534-4827df3eedcb"];
    internal static string? SelectPlan(IEnumerable<string> installed) =>
        Schemes.FirstOrDefault(id => installed.Contains(id,StringComparer.OrdinalIgnoreCase));
    internal static string? InstalledPlan()
    {
        using var schemes = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes");
        return SelectPlan(schemes?.GetSubKeyNames() ?? []);
    }
    const string Journal = @"SOFTWARE\Winimize\Legacy";
    [DllImport("powrprof.dll")]
    static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
    [DllImport("kernel32.dll")]
    static extern IntPtr LocalFree(IntPtr ptr);
    static string Active()
    {
        if (PowerGetActiveScheme(IntPtr.Zero,out var ptr) != 0) throw new IOException("Plano de energia indisponível.");
        try { return Marshal.PtrToStructure<Guid>(ptr).ToString(); }
        finally { LocalFree(ptr); }
    }
    static string Hibernate()
    {
        using var power = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power");
        return power?.GetValue("HibernateEnabled") switch
        {
            0 => "off",
            1 when power.GetValue("HiberFileType") is not 0 && power.GetValue("HiberFileSizePercent") is null or 0 => "on",
            _ => throw new IOException("Hibernação reduzida, personalizada ou indisponível. Revise nas Opções de Energia.")
        };
    }
    static async Task Execute(string file,string args)
    {
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,file),args)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory,
            RedirectStandardInput = true
        }) ?? throw new IOException("Falha ao iniciar o utilitário do Windows.");
        process.StandardInput.Close();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new IOException($"O Windows retornou o código {process.ExitCode}. Confira a configuração antes de repetir.");
    }
    internal static async Task<string> Run(Maintenance action, string? approvedScheme = null)
    {
        if (!Local.Admin) throw new UnauthorizedAccessException();
        if (action == Maintenance.Dns)
        {
            await Execute("ipconfig.exe","/flushdns");
            return "Cache DNS limpo.";
        }
        if (LegacyValues.Managed()) throw new InvalidOperationException("Gerenciamento externo ou indeterminado. Operação preservada.");
        if (action == Maintenance.RefreshPolicy)
        {
            await Execute("gpupdate.exe","/force /wait:-1");
            return "O gpupdate terminou. Confira os valores atualizados e reinicie se necessário.";
        }
        bool power = action is Maintenance.HighPower or Maintenance.RestorePower;
        bool restore = action is Maintenance.RestorePower or Maintenance.RestoreHibernate;
        string key = power ? "PlanoAnterior" : "HibernacaoAnterior";
        string Current() => power ? Active() : Hibernate();
        string current = Current();
        using var journal = Registry.LocalMachine.CreateSubKey(Journal);
        var before = journal.GetValue(key);
        if (restore && before == null) return "Sem alteração registrada para restaurar.";
        if (power && !restore && (approvedScheme == null || approvedScheme != InstalledPlan()))
            throw new IOException("Plano indisponível ou alterado após a revisão.");
        string applied = power ? (restore ? journal.GetValue("PlanoAplicado") as string : approvedScheme) ?? "" : "off";
        if (power && (!Schemes.Contains(applied) || before != null && !restore && journal.GetValue("PlanoAplicado") as string != applied))
            throw new IOException("Revise a cópia do plano anterior antes de continuar.");
        if (before != null && (before is not string original || original == applied ||
            (power ? !Guid.TryParseExact(original,"D",out _) : original != "on")))
            throw new IOException("Cópia anterior inválida.");
        if (restore && current == (string?)before)
        {
            journal.DeleteValue(key);
            if (power) journal.DeleteValue("PlanoAplicado",false);
            return "O estado original já estava presente.";
        }
        if (!restore && current == applied) return "Já configurado. Nada foi alterado.";
        if (restore ? current != applied : before != null && current != (string)before)
            throw new IOException("Mudança externa preservada.");
        if (!restore)
        {
            if (power) journal.SetValue("PlanoAplicado",applied);
            journal.SetValue(key,current);
            journal.Flush();
        }
        string target = restore ? (string)before! : applied;
        if (Current() != current) throw new IOException("Estado alterado antes da gravação.");
        await Execute("powercfg.exe",power ? "/setactive " + target : "-h " + target);
        if (Current() != target) throw new IOException("O estado final não foi confirmado.");
        if (restore)
        {
            journal.DeleteValue(key);
            if (power) journal.DeleteValue("PlanoAplicado",false);
        }
        return restore ? "Estado original restaurado e conferido." : "Alteração conferida. Use a opção de restauração nesta tela para desfazer.";
    }
}
