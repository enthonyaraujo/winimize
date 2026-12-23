namespace Winimize;

internal sealed partial class MainForm
{
    Logon logon = Logon.Empty;
    Launch[] launches = [];
    bool scanned;
    readonly HashSet<string> picked = [];
    void ScanStartup() => _ = ReadOnlyJob("Verificando os programas…", async token =>
    {
        var scan = await Scripts.Query<Launch[]>("Startup", token: token);
        status.Text = "Lendo o tempo de logon…";
        var metrics = await Task.Run(Logon.Read, token);
        token.ThrowIfCancellationRequested();
        launches = scan;
        logon = metrics;
        scanned = true;
        picked.RemoveWhere(id => !launches.Any(x => x.Eligible && x.Enabled == true && x.Identity == id));
    });
    void StartupPage()
    {
        Txt("Programas de inicialização", 26, 119, 514, 46, 16, Ink, true);
        Btn(scanned ? "Atualizar lista" : "Verificar entradas", 721, 126, 201, ScanStartup, true, symbol: Symbols.Refresh);
        Btn("Configurações", 549, 126, 162, () => Open("ms-settings:startupapps"));
        Txt("Use a ação na linha ou marque vários programas para desativar de uma vez.", 26, 171, 725, 36, 10, Soft);
        var list = Grid(true, 218, 322, ("Programa", 236), ("Origem", 129), ("Inicialização", 145), ("Impacto", 100), ("RAM", 102), ("Ação", 165));
        bool Saved(Launch x) => history.Changes.ContainsKey(x.Setting.Id);
        string ActionText(Launch x) => !x.Eligible ? x.Origin == "Tarefa" ? "Ver no Agendador" : "Ver no Windows" :
            x.Enabled == true ? "Desativar" : "Ativar";
        void Toggle(Launch x)
        {
            if (!x.Eligible)
            {
                Open(x.Origin == "Tarefa" ? Path.Combine(Environment.SystemDirectory, "taskschd.msc") : "ms-settings:startupapps");
                return;
            }
            ChangeStartup(Saved(x), x);
        }
        var impacts = launches.Select(item => (item, cost: logon.Match(item, launches)))
            .OrderByDescending(x => x.item.Eligible).ThenByDescending(x => x.cost?.Rank ?? 0)
            .ThenByDescending(x => logon.Resident.GetValueOrDefault(x.item.Path)).ThenBy(x => x.item.Name);
        foreach (var (x,cost) in impacts)
        {
            var ram = logon.Resident.TryGetValue(x.Path, out var value) ? $"{value / 1048576d:0} MiB" : "—";
            var row = list.Items.Add(new ListViewItem([x.Name, x.Origin, x.Status, cost?.Label ?? "—", ram, ActionText(x)])
            {
                Tag = x,
                Checked = picked.Contains(x.Identity),
                ToolTipText = x.Path + "\r\n" + (Saved(x) ? "Alteração registrada pelo Winimize" : x.State),
                UseItemStyleForSubItems = false,
                ForeColor = x.Eligible ? Ink : Soft
            });
            if (x.Eligible && history.Changes.TryGetValue(x.Setting.Id, out var saved) && !saved.Pending &&
                x.Active(saved.Applied) == x.Enabled) row.SubItems[2].Text += " · Winimize";
            row.SubItems[2].ForeColor = x.Enabled switch { true => Green, false => Soft, _ => Alert };
            row.SubItems[5].ForeColor = x.Eligible ? Blue : Soft;
            if (!x.Eligible || x.Enabled != true) list.ReadOnlyRows.Add(row);
        }
        void Details()
        {
            if (list.SelectedItems.Count == 0) { Warn("Selecione um programa."); return; }
            var x = (Launch)list.SelectedItems[0].Tag!;
            var cost = logon.Match(x, launches);
            bool restore = x.Eligible && Saved(x);
            var evidence = cost == null ? "Sem medição individual confiável no logon." :
                $"StartupInfo · {logon.At:g} · {cost.Label} · CPU {cost.CpuUs / 1000d:0.#} ms · disco {cost.Disk / 1048576d:0.##} MiB";
            string recommendation = !x.Eligible ? "Somente leitura no Winimize. Consulte a origem pelo botão abaixo." :
                restore ? "O Winimize tem uma cópia anterior. Inverter a ação restaura essa cópia." :
                x.State == "Desativada" ? "Já desativada." :
                cost?.Rank == 3 || logon.Resident.GetValueOrDefault(x.Path) >= ProcessSurvey.ReviewThreshold(reading?.Total ?? 16)
                ? "Revise se precisa deste programa a cada logon." : "Mantenha se precisa dele ao entrar.";
            if (Review(x.Name, $"{x.Origin} · {x.Status}\r\n{x.Path}\r\nEditora verificada · {(x.Publisher == "" ? "—" : x.Publisher)}\r\n\r\n{evidence}\r\nRAM atual do maior processo nesse caminho · {list.SelectedItems[0].SubItems[4].Text}. Um processo aberto não prova inicialização automática.\r\n\r\n{recommendation}\r\nDesativar pode atrasar sincronização, avisos e backup até abrir o aplicativo. Não encerra programas em uso.",
                ActionText(x))) Toggle(x);
        }
        list.MouseMove += (_, e) =>
        {
            var hit = list.HitTest(e.Location);
            list.Cursor = hit.Item != null && hit.SubItem == hit.Item.SubItems[5] ? Cursors.Hand : Cursors.Default;
        };
        list.MouseClick += (_, e) =>
        {
            var hit = list.HitTest(e.Location);
            if (e.Button == MouseButtons.Left && hit.Item?.Tag is Launch x && hit.SubItem == hit.Item.SubItems[5])
                BeginInvoke(() => { if (!busy && !list.IsDisposed) Toggle(x); });
        };
        list.MouseDoubleClick += (_, e) =>
        {
            var hit = list.HitTest(e.Location);
            if (hit.Item != null && hit.SubItem != hit.Item.SubItems[5]) Details();
        };
        list.KeyDown += (_, e) =>
        {
            if (!busy && e.KeyCode == Keys.Enter && list.SelectedItems.Count == 1)
            {
                e.SuppressKeyPress = true;
                Toggle((Launch)list.SelectedItems[0].Tag!);
            }
        };
        Btn("Detalhes", 444, 617, 136, Details, symbol: Symbols.Info).Enabled = launches.Length > 0;
        if (launches.Length == 0)
        {
            list.Visible = false;
            OptionRow(222, Symbols.Power, scanned ? "Nenhuma entrada visível nesta conta" : "Verifique o que inicia com o Windows",
                scanned ? "Você pode verificar novamente após instalar um programa." : "Use Verificar entradas para consultar programas, atalhos e tarefas de logon.");
            OptionRow(293, Symbols.Shield, "Escolha individual", "Nenhum programa vem marcado. Alterações do computador podem afetar outras contas.");
            OptionRow(364, Symbols.Undo, "Restauração", "Você pode reativar as entradas que desativou aqui. A alteração vale para os próximos logons.");
        }
        list.ItemCheck += (_, e) =>
        {
            var x = (Launch)list.Items[e.Index].Tag!;
            if (list.ReadOnlyRows.Contains(list.Items[e.Index])) { e.NewValue = e.CurrentValue; return; }
            if (e.NewValue == CheckState.Checked) picked.Add(x.Identity); else picked.Remove(x.Identity);
        };
        if (launches.Length > 0) Txt("Um app aberto pode estar desativado na inicialização. Veja o caminho em Detalhes.", 26, 551, 891, 35, 10, Soft);
        foreach (ListViewItem row in list.Items) if (((Launch)row.Tag!).Duplicate(launches)) { row.SubItems[1].Text += " · repetida"; row.SubItems[1].ForeColor = Alert; }
        status.Width = S(408);
        var review = Btn("Selecionar", 724, 617, 198, () =>
        {
            if (picked.Count > 0) ChangeStartup(false);
            else if (list.SelectedItems.Count == 1) Toggle((Launch)list.SelectedItems[0].Tag!);
        }, true);
        Btn("Restaurar", 590, 617, 124, () => ChangeStartup(true), symbol: Symbols.Undo).Enabled = scanned && launches.Any(x => x.Eligible && Saved(x));
        var selectable = list.Items.Cast<ListViewItem>().Where(row => !list.ReadOnlyRows.Contains(row)).ToArray();
        var markAll = Btn("Marcar todos", 765, 170, 157, () =>
        {
            bool mark = selectable.Any(row => !row.Checked);
            list.BeginUpdate();
            try { foreach (var row in selectable) row.Checked = mark; }
            finally { list.EndUpdate(); }
        }, h:31);
        markAll.Enabled = selectable.Length > 0;
        void UpdateSelection()
        {
            markAll.Text = selectable.Length > 0 && selectable.All(row => row.Checked) ? "Desmarcar todos" : "Marcar todos";
            var current = list.SelectedItems.Count == 1 ? list.SelectedItems[0].Tag as Launch : null;
            review.Text = picked.Count > 0 ? $"Desativar ({picked.Count})" : current != null ? ActionText(current) : "Selecione uma linha";
            review.Enabled = scanned && (picked.Count > 0 || current != null);
            status.Text = scanned ? $"{launches.Count(x => x.Enabled == true)} ativadas    /    {launches.Count(x => x.Enabled == false)} desativadas    /    {launches.Count(x => x.Eligible)} editáveis" : "Aguardando verificação.";
        }
        list.SelectedIndexChanged += (_, _) => UpdateSelection();
        list.ItemChecked += (_, _) => UpdateSelection();
        UpdateSelection();
    }
    void ChangeStartup(bool restore, Launch? only = null)
    {
        if (!scanned) { Warn("Verifique as entradas primeiro."); return; }
        var entries = launches.Where(x => x.Eligible && (only != null ? x == only :
            restore ? history.Changes.ContainsKey(x.Setting.Id) : x.Enabled == true && picked.Contains(x.Identity))).ToArray();
        var registry = new StartupValues(entries);
        var startup = new Planner(registry, history, Backups.Save);
        var byId = entries.DistinctBy(x => x.Setting.Id).ToDictionary(x => x.Setting.Id);
        var items = byId.Values.Select(x => x.ActionFor(history)).ToArray();
        var desired = items.Where(x => !history.Changes.TryGetValue(x.Id, out var copy) ||
            copy.Pending && byId[x.Id].Active(copy.Before) == byId[x.Id].Enabled).Select(x => x.Id).ToHashSet();
        var plan = startup.Plan(items, desired, restore && only == null);
        var missing = history.Changes.Keys.Count(id => id.StartsWith("startup.") && !launches.Any(x => x.Eligible && x.Setting.Id == id));
        string absent = restore && missing > 0 ? $"\r\n{missing} cópia(s) preservada(s) sem destino verificável. Confira a origem do programa." : "";
        if (plan.Changes.Count == 0) { Review("Inicialização", "Nenhuma mudança disponível.\r\n" + plan.Describe() + absent); return; }
        var priorId = Reports.Waiting?.Id;
        string verb = only != null ? only.Enabled == true ? "Desativar" : "Ativar" : restore ? "Restaurar" : "Desativar";
        string intro = only != null ? $"{verb} {only.Name} no próximo logon?\r\n{only.Path}\r\n" : "";
        string actions = string.Join("\r\n", plan.Changes.Select(c =>
            byId[c.Item.Id].Name + " · " + byId[c.Item.Id].Origin + " · " + (byId[c.Item.Id].Active(c.To) == true ? "Ativada" : "Desativada")));
        string scope = entries.Any(x => x.Machine || x.Origin == "Tarefa") ? "Algumas alterações podem afetar todas as contas. " : "Somente nesta conta. ";
        if (entries.Any(x => x.Origin == "Tarefa")) scope += "A ação altera a tarefa inteira, inclusive outros gatilhos. ";
        if (entries.Any(x => x.Once)) scope += "Pausar RunOnce pode impedir a conclusão de uma instalação. ";
        if (!Review("Inicialização", intro + scope + "Desativar pode interromper atualizações, sincronização e avisos de segurança. Os processos abertos continuam em execução." +
            (Reports.Waiting != null ? " A comparação anterior será substituída se houver mudanças." : "") + "\r\n\r\n" + actions + "\r\n" + string.Join("\r\n", plan.Notes) + absent, verb)) return;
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
            if (entries.Any(x => !current.Any(x.Matches)))
            {
                picked.Clear();
                scanned = false;
                launches = [];
                throw new InvalidOperationException("A inicialização mudou. Verifique as entradas novamente antes de aplicar.");
            }
            if (Reports.Waiting?.Id is string pendingId && priorId != pendingId)
                throw new InvalidOperationException("Existe outra comparação. Revise a seleção novamente.");
            status.Text = "Atualizando a inicialização…";
            var changes = await Task.Run(() => startup.Apply(plan));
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
            picked.Clear();
            launches = launches.Select(x =>
            {
                if (!entries.Contains(x)) return x;
                try
                {
                    var enabled = x.Active(registry.Get(x.Setting));
                    return x with { Enabled = enabled, Eligible = enabled != null, State = enabled == true ? "Ativada" : "Desativada" };
                }
                catch { return x with { Enabled = null, Eligible = false, State = "Atualize a lista" }; }
            }).ToArray();
            result += "\r\n\r\n" + string.Join("\r\n", launches.Where(x => entries.Any(a => a.Identity == x.Identity)).Select(x => x.Name + " · " + x.Status));
            Review("Resultado da inicialização", result);
        });
    }
}
