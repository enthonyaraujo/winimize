using System.Diagnostics;
namespace Winimize;

internal sealed partial class MainForm
{
    void ReportPage()
    {
        Txt("Antes e depois", 26, 123, 360, 42, 16, Ink, true);
        var waiting = Reports.Waiting;
        status.Text = waiting == null ? "Comparação de desempenho" : "Medição pendente";
        using var p = Process.GetCurrentProcess();
        OptionRow(177, Symbols.Clock, waiting == null ? "Nenhuma medição pendente" : "Aguardando reinicialização",
            waiting == null ? "Ao aplicar ajustes, o Winimize pode comparar o consumo antes e depois de reiniciar." : $"Medição de {waiting.Before.Time:g}. Reinicie o computador e entre na mesma conta.");
        OptionRow(248, Symbols.Chart, "Memória do Winimize", $"{p.WorkingSet64 / 1048576d:0.#} MB de RAM residente ao abrir esta página.");
        Txt("Última comparação", 26, 330, 840, 34, 12, Ink, true);
        var report = Reports.Last;
        if (report == "Sem relatório concluído.")
            OptionRow(379, Symbols.History, "Sem relatório concluído", "Os resultados de CPU, memória, processos e serviços aparecerão aqui quando a comparação terminar.");
        else Add(new TextBox
        {
            Text = report,
            ReadOnly = true,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Font = Type(10.5f),
            ForeColor = Ink,
            BackColor = Surface,
            BorderStyle = BorderStyle.None
        }, 26, 377, 896, 196);
        Btn("Últimas alterações", 724, 617, 198, () => Review("Registro da última aplicação", Local.Read<string>("resultado.json") ?? "Sem alterações registradas."), symbol: Symbols.History);
        if (waiting != null)
        {
            status.Width = S(322);
            Btn("Cancelar medição", 535, 617, 179, () => { if (Review("Cancelar medição", "Excluir a tarefa e a medição pendente?", "Excluir")) { Reports.Cancel(); Render(); } });
            if (Reports.Rebooted(waiting)) Btn("Concluir agora", 365, 617, 160, () => _ = Run("Medindo…", async () => { await Reports.Finish(waiting.Id); }));
        }
    }
}
