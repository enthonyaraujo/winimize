using System.Globalization;
using System.Runtime.CompilerServices;
[assembly: InternalsVisibleTo("Testes")]
namespace Winimize;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
        ApplicationConfiguration.Initialize();
        try
        {
            bool report = args is ["--relatorio", _];
            bool originals = args is ["--originais","0" or "1" or "2"];
            bool maximum = args is ["--maximo","aplicar" or "restaurar",_,_] && Guid.TryParseExact(args[2],"N",out _)
                && args[3].Length==64 && args[3].All(Uri.IsHexDigit);
            if (maximum) Environment.ExitCode = 3;
            bool machine = (maximum || originals || args is ["--politicas" or "--manutencao"]) && Local.Admin;
            bool apps = args is ["--aplicativos", _] && args[1].Length == Catalog.All.Length && args[1].All(c => c is '0' or '1') && Local.Admin;
            using var gate = new Mutex(true, machine ? @"Global\Winimize.Politicas" : @"Global\Winimize." + System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value + "." + (report ? "medir" : apps ? "apps" : "painel"), out bool first);
            if (!first) { if (maximum) Environment.ExitCode=5; return; }
            if (maximum && machine)
            {
                using var window = new MainForm(machine:true);
                Environment.ExitCode = window.ReviewMachine(args[1]=="aplicar",Guid.Parse(args[2]),args[3]);
                return;
            }
            if (report)
            {
                var pending = Reports.Waiting;
                if (pending?.Id != args[1] || !Reports.Rebooted(pending)) return;
                using var collector = new MainForm();
                collector.CollectAfterLogon(pending);
                return;
            }
            if (args.Length == 0 || apps || machine) Application.Run(new MainForm(apps ? args[1] : null, machine,
                args is ["--manutencao"], originals ? int.Parse(args[1]) : null));
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Winimize", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}
