namespace Winimize;

internal sealed partial class MainForm
{
    Launch[] launches = [];
    bool scanned;
    readonly HashSet<string> picked = [];
    void StartupPage()
    {
        Txt("Programas de inicialização", 26, 119, 514, 46, 16, Ink, true);
        Btn("Verificar entradas", 721, 126, 201, () => _ = Run("Lendo entradas, atalhos e tarefas…", async () =>
        {
            launches = await Scripts.Query<Launch[]>("Startup"); scanned = true;
            picked.RemoveWhere(id => !launches.Any(x => x.Eligible && x.Identity == id));
        }), true, symbol: Symbols.Search);
        Txt("Marque apenas o que deseja desativar nesta conta. As escolhas permanecem ao mudar o tipo de otimização.", 26, 171, 896, 36, 10, Soft);
        var list = Grid(true, 218, 322, ("Programa", 248), ("Origem", 144), ("Estado", 162), ("Executável", 313));
        foreach (var x in launches.OrderByDescending(x => x.Eligible).ThenByDescending(x => x.Duplicate(launches)).ThenBy(x => x.Name))
        {
            var state = history.Changes.ContainsKey(x.Setting.Id) && x.Eligible ? "Pelo Winimize" : x.State;
            var row = list.Items.Add(new ListViewItem([x.Name, x.Origin, state, x.Path])
            {
                Tag = x,
                Checked = picked.Contains(x.Identity),
                ToolTipText = x.Path,
                ForeColor = x.Eligible ? Ink : Soft
            });
            if (!x.Eligible || x.State == "Desativada" || state == "Pelo Winimize") list.ReadOnlyRows.Add(row);
        }
        if (launches.Length == 0)
        {
            list.Visible = false;
            OptionRow(222, Symbols.Power, scanned ? "Nenhuma entrada visível nesta conta" : "Verifique o que inicia com o Windows",
                scanned ? "Você pode verificar novamente após instalar um programa." : "Use Verificar entradas para consultar programas, atalhos e tarefas de logon.");
            OptionRow(293, Symbols.Shield, "Escolha individual", "Nenhum programa vem marcado. Entradas desconhecidas, da máquina e tarefas ficam disponíveis apenas para consulta.");
            OptionRow(364, Symbols.Undo, "Restauração", "Você pode reativar as entradas que desativou aqui. A alteração vale para os próximos logons.");
        }
        list.ItemCheck += (_, e) =>
        {
            var x = (Launch)list.Items[e.Index].Tag!;
            if (list.ReadOnlyRows.Contains(list.Items[e.Index])) { e.NewValue = e.CurrentValue; return; }
            if (e.NewValue == CheckState.Checked) picked.Add(x.Identity); else picked.Remove(x.Identity);
        };
        if (launches.Length > 0) Txt($"{launches.Count(x => x.Duplicate(launches))} entradas com destino e argumentos repetidos. Uma repetição não comprova abertura dupla.", 26, 551, 891, 35, 10, Soft);
        foreach (ListViewItem row in list.Items) if (((Launch)row.Tag!).Duplicate(launches)) { row.SubItems[1].Text += " · repetida"; row.ForeColor = Alert; }
        var review = Btn("Revisar seleção", 724, 617, 198, () => ChangeStartup(false), true, symbol: Symbols.List);
        Btn("Restaurar", 590, 617, 124, () => ChangeStartup(true), symbol: Symbols.Undo).Enabled = scanned && launches.Length > 0;
        void UpdateSelection()
        {
            review.Enabled = scanned && picked.Count > 0;
            status.Text = scanned ? $"{picked.Count} selecionados de {launches.Length} entradas" : "Aguardando verificação.";
        }
        list.ItemChecked += (_, _) => UpdateSelection();
        UpdateSelection();
    }
    void ChangeStartup(bool restore)
    {
        if (!scanned) { Warn("Verifique as entradas primeiro."); return; }
        var entries = launches.Where(x => x.Eligible && (restore || picked.Contains(x.Identity))).ToArray();
        var plan = planner.Plan(entries.Select(x => x.Setting), entries.Select(x => x.Setting.Id).ToHashSet(), restore);
        if (plan.Changes.Count == 0) { Review("Inicialização", "Nenhuma mudança disponível.\r\n" + plan.Describe()); return; }
        if (!Review("Inicialização", "Somente nesta conta. Pode interromper sincronização e avisos. O efeito depende da versão do Windows." +
            (Reports.Waiting != null ? " A comparação pendente será cancelada." : "") + "\r\n\r\n" + plan.Describe(), "Aplicar")) return;
        _ = Run("Conferindo os destinos…", async () =>
        {
            var current = await Scripts.Query<Launch[]>("Startup");
            if (entries.Any(x => !current.Contains(x))) throw new InvalidOperationException("Entradas alteradas. Faça outra verificação.");
            Reports.Cancel();
            var result = string.Join("\r\n", planner.Apply(plan));
            Local.Save("resultado.json", result);
            picked.Clear(); scanned = false; launches = [];
            Review("Resultado da inicialização", result);
        });
    }
}
