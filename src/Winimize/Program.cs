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
            bool machine = (originals || args is ["--politicas" or "--manutencao"]) && Local.Admin;
            bool apps = args is ["--aplicativos", _] && args[1].Length == Catalog.All.Length && args[1].All(c => c is '0' or '1') && Local.Admin;
            using var gate = new Mutex(true, machine ? @"Global\Winimize.Politicas" : @"Global\Winimize." + System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value + "." + (report ? "medir" : apps ? "apps" : "painel"), out bool first);
            if (!first) return;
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
