using System.Diagnostics;
namespace Winimize;

internal sealed partial class MainForm
{
    // Render the same WinForms shell without showing it or starting dashboard queries.
    internal void CollectAfterLogon(Pending pending)
    {
        tab = pending.VerifyIds?.Any(id => id.StartsWith("startup.")) == true ? 1 : 6;
        Render();
        _ = Handle;
        foreach (Control control in canvas.Controls) _ = control.Handle;
        var result = Task.Run(() => Reports.Finish(pending.Id, true)).GetAwaiter().GetResult();
        if (result != null)
        {
            using var dialog = BuildDialog("Relatório após o logon", result);
            dialog.StartPosition = FormStartPosition.CenterScreen;
            dialog.ShowDialog();
        }
    }
    void ReportPage()
    {
        Txt("Antes e depois", 26, 123, 360, 42, 16, Ink, true);
        var waiting = Reports.Waiting;
        Comparison[] comparisons;
        try { comparisons = Reports.History; }
        catch { comparisons = []; }
        Btn("Histórico", 465, 125, 135, () => Review("Últimas comparações", string.Join("\r\n\r\n────────────\r\n\r\n",
            comparisons.Select(x => x.Result))), symbol: Symbols.History).Enabled = comparisons.Length > 0;
        Btn("Exportar métricas", 610, 125, 185, () =>
        {
            using var save = new SaveFileDialog { FileName = "Winimize-metricas.json", Filter = "JSON|*.json" };
            if (save.ShowDialog(this) == DialogResult.OK) File.WriteAllText(save.FileName, Reports.Export(comparisons));
        }).Enabled = comparisons.Length > 0;
        Btn("Atualizar", 805, 125, 117, Render, symbol: Symbols.Refresh);
        status.Text = waiting == null ? "Comparação de desempenho" :
            waiting.DeliveryCheck!=null ? "Verificação do DoSvc pendente" : "Medição pendente";
        using var p = Process.GetCurrentProcess();
        OptionRow(177, Symbols.Clock, waiting == null ? "Nenhuma medição pendente" : "Aguardando reinicialização",
            waiting == null ? "Ao aplicar ajustes, o Winimize pode comparar o consumo antes e depois de reiniciar." :
            waiting.DeliveryCheck!=null ? "Após reiniciar, entre nesta conta para conferir o DoSvc. A verificação não altera o serviço." :
            $"Medição de {waiting.Before.Time:g}. Reinicie o computador e entre na mesma conta.");
        OptionRow(248, Symbols.Chart, "Memória do Winimize", $"{p.WorkingSet64 / 1048576d:0.#} MiB de RAM residente ao abrir esta página.");
        Txt("Último relatório", 26, 330, 840, 34, 12, Ink, true);
        string report;
        try { report = Reports.Last; }
        catch { report = "Não foi possível ler o último resultado. Confira o histórico."; }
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
        Btn("Últimas alterações", 724, 617, 198, () => Review("Últimas alterações", Local.Read<string[]>("operacoes.json") is { Length: > 0 } rows ? string.Join("\r\n\r\n", rows) : Local.Read<string>("resultado.json") ?? "Sem alterações registradas."), symbol: Symbols.History);
        if (waiting == null && comparisons.Length > 0 && Reports.CanRepeat(comparisons[0]))
        {
            status.Width = S(470);
            Btn("Medir novamente", 522, 617, 192, () => _ = Run("Repetindo a coleta…", async () =>
                Review("Nova leitura · sem substituir o relatório", await Reports.Repeat(comparisons[0]))));
        }
        if (waiting != null)
        {
            status.Width = S(322);
            Btn("Cancelar relatório", 535, 617, 179, () => { if (Review("Cancelar relatório", "Excluir a tarefa e as verificações pendentes?", "Excluir")) { Reports.Cancel(); Render(); } });
            if (Reports.Rebooted(waiting)) Btn("Concluir agora", 365, 617, 160, () => _ = Run("Medindo…", async () => { await Reports.Finish(waiting.Id, true); }));
        }
    }
}
