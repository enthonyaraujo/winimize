namespace Winimize;

internal sealed partial class MainForm
{
    SurveyResult? survey;
    bool showSurvey, descending = true;
    int sortBy = 2;

    void SurveyPage(SurveyResult result)
    {
        Txt("Consumo por processo", 26, 119, 360, 46, 16, Ink, true);
        Btn("Diagnóstico", 505, 124, 202, () => { showSurvey = false; Render(); });
        Btn("Medir de novo", 717, 124, 205, () => Analyze(result.Extended), true, symbol: Symbols.Refresh);
        string cpu = result.Cpu is double value ? $"{value:0.0}%" : "—";
        Txt("CPU   " + cpu, 26, 172, 155, 36, 11, Blue, true);
        Txt($"RAM   {result.Used:0.0} de {result.Total:0.0} GiB", 188, 172, 200, 36, 11, Green, true);
        var time = Txt($"{result.Rows.Length} processos   ·   {(result.Extended ? "30 intervalos" : "Prévia rápida")}   ·   {result.Finished:T}",
            464, 172, 458, 36, 10, Soft);
        time.TextAlign = ContentAlignment.MiddleRight;
        string[] columns = ["Processo","PID","CPU","RAM","Privada","E/S","P95","Amostras"];
        var grid = Grid(false, 218, 322, ("",200),("",68),("",86),("",106),("",106),("",120),("",78),("",110));
        grid.AccessibleName = "Consumo por processo. Clique em um cabeçalho para ordenar.";
        grid.HeaderStyle = ColumnHeaderStyle.Clickable;
        var maxCpu = result.Rows.Select(x => x.Cpu).DefaultIfEmpty().Max();
        var maxMemory = result.Rows.Select(x => (double)x.P.Working).DefaultIfEmpty().Max();
        void Fill()
        {
            grid.BeginUpdate();
            grid.Items.Clear();
            for (int i=0; i<columns.Length; i++)
                grid.Columns[i].Text = columns[i] + (sortBy == i ? descending ? "  ↓" : "  ↑" : "");
            var known = result.Rows.OrderBy(x => x.SortKey(sortBy) == null);
            var sorted = descending ? known.ThenByDescending(x => x.SortKey(sortBy)) : known.ThenBy(x => x.SortKey(sortBy));
            foreach (var x in sorted.ThenBy(x => x.P.Name))
            {
                string io = x.Io switch { null => "—", >= 1048576 => $"{x.Io / 1048576:0.0} MiB/s", _ => $"{x.Io / 1024:0.#} KiB/s" };
                var row = new ListViewItem([x.P.Name,x.P.Id.Pid.ToString(),$"{x.Cpu:0.0}%",
                    $"{x.P.Working / 1048576d:N0} MiB",$"{x.P.Private / 1048576d:N0} MiB",io,
                    x.P95 is double peak ? $"{peak:0.0}%" : "—",x.Count.ToString()])
                {
                    Tag = x, UseItemStyleForSubItems = false, ToolTipText = $"{x.P.Name} · PID {x.P.Id.Pid}"
                };
                if (maxCpu > 0) row.SubItems[2].Tag = new Bar(x.Cpu / maxCpu, Blue);
                if (maxMemory > 0) row.SubItems[3].Tag = new Bar(x.P.Working / maxMemory, Green);
                grid.Items.Add(row);
            }
            grid.EndUpdate();
        }
        grid.ColumnClick += (_, e) =>
        {
            descending = e.Column == sortBy ? !descending : e.Column != 0;
            sortBy = e.Column;
            Fill();
            if (grid.Items.Count > 0) grid.TopItem = grid.Items[0];
        };
        Fill();
        if (result.Rows.Length == 0)
        {
            grid.Visible = false;
            OptionRow(222, Symbols.Info, "Sem amostras válidas", "Tente medir novamente.");
        }
        Txt("Clique no cabeçalho para ordenar. As barras indicam o uso relativo por coluna.", 26, 551, 885, 34, 10, Soft);
        status.Width = S(430);
        status.Text = "Leitura concluída.";
        Btn("Entender colunas", 490, 617, 190, () => Review("Como ler a tabela",
            "CPU · uso médio de todos os processadores lógicos.\r\nRAM · memória residente. Pode conter páginas compartilhadas.\r\nPrivada · memória comprometida pelo processo.\r\nE/S · taxa de leitura e gravação, incluindo operações fora do disco.\r\nP95 · 95% das leituras de CPU ficaram neste valor ou abaixo. Exige 24 amostras válidas.\r\nAmostras · intervalos medidos para o mesmo processo. Um traço indica dado indisponível."), symbol: Symbols.Info);
        Btn("Recomendações", 690, 617, 232, () => Review("Recomendações para esta leitura",
            string.Join("\r\n\r\n", result.Notes.Select(n => "• " + n))), symbol: Symbols.List);
    }
    sealed record Bar(double Fraction, Color Tint);
}
