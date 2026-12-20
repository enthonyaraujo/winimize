namespace Winimize;

internal sealed partial class MainForm
{
    Logon logon = Logon.Empty;
    Launch[] launches = [];
    bool scanned;
    readonly HashSet<string> picked = [];
    void StartupPage()
    {
        Txt("Programas de inicialização", 26, 119, 514, 46, 16, Ink, true);
        Btn("Verificar entradas", 721, 126, 201, () => _ = ReadOnlyJob("Lendo entradas, atalhos e tarefas…", async token =>
        {
            var scan = await Scripts.Query<Launch[]>("Startup", token: token);
            var metrics = await Task.Run(Logon.Read, token);
            token.ThrowIfCancellationRequested();
            launches = scan;
            logon = metrics;
            scanned = true;
            picked.RemoveWhere(id => !launches.Any(x => x.Eligible && x.Identity == id));
        }), true, symbol: Symbols.Search);
        Btn("Configurações", 549, 126, 162, () => Open("ms-settings:startupapps"));
        Txt("Marque apenas o que deseja desativar nesta conta. Clique duas vezes para ver a evidência e as opções.", 26, 171, 896, 36, 10, Soft);
        var list = Grid(true, 218, 322, ("Programa", 191), ("Origem", 125), ("Estado", 165), ("Logon", 99), ("RAM", 90), ("Executável", 197));
        var impacts = launches.Select(item => (item, cost: logon.Match(item, launches)))
            .OrderByDescending(x => x.item.Eligible).ThenByDescending(x => x.cost?.Rank ?? 0)
            .ThenByDescending(x => logon.Resident.GetValueOrDefault(x.item.Path)).ThenBy(x => x.item.Name);
        foreach (var (x,cost) in impacts)
        {
            var state = history.Changes.ContainsKey(x.Setting.Id) && x.Eligible ? "Pelo Winimize" : x.State;
            if (state == "Pelo Winimize" && x.State != "Desativada") state = "Estado alterado";
            var ram = logon.Resident.TryGetValue(x.Path, out var value) ? $"{value / 1048576d:0} MiB" : "—";
            var row = list.Items.Add(new ListViewItem([x.Name, x.Origin, state, cost?.Label ?? "—", ram, x.Path])
            {
                Tag = x,
                Checked = picked.Contains(x.Identity),
                ToolTipText = x.Path,
                ForeColor = x.Eligible ? Ink : Soft
            });
            if (!x.Eligible || x.State == "Desativada" || history.Changes.ContainsKey(x.Setting.Id)) list.ReadOnlyRows.Add(row);
        }
        void Details()
        {
            if (list.SelectedItems.Count == 0) { Warn("Selecione um programa."); return; }
            var x = (Launch)list.SelectedItems[0].Tag!;
            var cost = logon.Match(x, launches);
            bool restore = x.Eligible && history.Changes.ContainsKey(x.Setting.Id);
            var evidence = cost == null ? "Sem medição individual confiável no logon." :
                $"StartupInfo · {logon.At:g} · {cost.Label} · CPU {cost.CpuUs / 1000d:0.#} ms · disco {cost.Disk / 1048576d:0.##} MiB";
            string recommendation = !x.Eligible ? "Somente leitura. Confirme a origem nas Configurações do Windows." :
                restore ? "Confira se o programa reapareceu por outra origem." :
                x.State == "Desativada" ? "Já desativada." :
                cost?.Rank == 3 || logon.Resident.GetValueOrDefault(x.Path) >= ProcessSurvey.ReviewThreshold(reading?.Total ?? 16)
                ? "Revise se precisa deste programa a cada logon." : "Mantenha se precisa dele ao entrar.";
            if (Review(x.Name, $"{x.Origin} · {x.State}\r\n{x.Path}\r\nEditora verificada · {(x.Publisher == "" ? "—" : x.Publisher)}\r\n\r\n{evidence}\r\nRAM atual do maior processo nesse caminho · {list.SelectedItems[0].SubItems[4].Text}. Um processo aberto não prova inicialização automática.\r\n\r\n{recommendation}\r\nDesativar pode atrasar sincronização, avisos e backup até abrir o aplicativo. Não encerra programas em uso.",
                restore ? "Restaurar" : null) && restore) ChangeStartup(true, x);
        }
        list.DoubleClick += (_, _) => Details();
        Btn("Detalhes", 444, 617, 136, Details, symbol: Symbols.Info).Enabled = launches.Length > 0;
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
        if (launches.Length > 0) Txt($"{launches.Count(x => x.Duplicate(launches))} entradas com destino e argumentos repetidos. O traço indica dado indisponível. RAM do maior processo.", 26, 551, 891, 35, 10, Soft);
        foreach (ListViewItem row in list.Items) if (((Launch)row.Tag!).Duplicate(launches)) { row.SubItems[1].Text += " · repetida"; row.ForeColor = Alert; }
        status.Width = S(408);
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
    void ChangeStartup(bool restore, Launch? only = null)
    {
        if (!scanned) { Warn("Verifique as entradas primeiro."); return; }
        var entries = launches.Where(x => x.Eligible && (restore ? history.Changes.ContainsKey(x.Setting.Id) && (only == null || x == only) : picked.Contains(x.Identity))).ToArray();
        var plan = planner.Plan(entries.Select(x => x.Setting), entries.Select(x => x.Setting.Id).ToHashSet(), restore);
        var missing = history.Changes.Keys.Count(id => id.StartsWith("startup.") && !launches.Any(x => x.Eligible && x.Setting.Id == id));
        string absent = restore && missing > 0 ? $"\r\n{missing} cópia(s) preservada(s) sem destino verificável. Confira o programa e a assinatura." : "";
        if (plan.Changes.Count == 0) { Review("Inicialização", "Nenhuma mudança disponível.\r\n" + plan.Describe() + absent); return; }
        var priorId = Reports.Waiting?.Id;
        if (!Review("Inicialização", "Somente nesta conta. Pode interromper sincronização e avisos. O efeito depende da versão do Windows." +
            (Reports.Waiting != null ? " A comparação anterior será substituída se houver mudanças." : "") + "\r\n\r\n" + plan.Describe() + absent, "Aplicar")) return;
        _ = Run("Conferindo os destinos…", async () =>
        {
            Reading? before = null;
            string warning = "";
            if (!restore && plan.HasWrites)
            {
                status.Text = "Medindo antes da alteração…";
                try { before = await Meter.Sample(); }
                catch { warning = "Medição inicial indisponível."; }
            }
            status.Text = "Conferindo os destinos…";
            var current = await Scripts.Query<Launch[]>("Startup");
            if (entries.Any(x => !current.Any(x.Matches))) throw new InvalidOperationException("Entradas alteradas. Faça outra verificação.");
            if (Reports.Waiting?.Id is string pendingId && priorId != pendingId)
                throw new InvalidOperationException("Existe outra comparação. Revise a seleção novamente.");
            var changes = planner.Apply(plan);
            var result = string.Join("\r\n", changes.Concat(plan.Notes)) + absent;
            if (changes.Any(x => x.StartsWith("OK")))
            {
                try
                {
                    if (before == null) Reports.Cancel();
                    else
                    {
                        Reports.Schedule(before, result, entries.Where(x => history.Changes.GetValueOrDefault(x.Setting.Id) is { Pending: false })
                            .Select(x => x.Setting.Id).ToArray());
                        result += "\r\nReinicie e entre na mesma conta para verificar o resultado.";
                    }
                }
                catch (Exception e) { warning = "Comparação indisponível. " + e.Message; }
            }
            result += "\r\n" + warning;
            RecordResult(result);
            picked.Clear(); scanned = false; launches = [];
            Review("Resultado da inicialização", result);
        });
    }
}
