namespace Winimize;

internal sealed partial class MainForm
{
    bool Wanted(Setting item) => Choice.Wants(item, mode, custom, restart);
    void OptimizationPage()
    {
        Txt("Tipo de otimização", 26, 119, 300, 45, 16, Ink, true);
        Btn("Scripts originais e políticas", 313, 124, 255, () => Navigate(8), symbol: Symbols.List);
        var saved = Txt("", 582, 121, 340, 40, 10, Soft, true);
        saved.TextAlign = ContentAlignment.MiddleRight;
        for (int i = 0; i < modes.Length; i++)
        {
            int index = i;
            var button = (FluentButton)Btn(modes[i], 26 + 302 * i, 174, 292, () => { mode = index; Render(); }, false, 39);
            button.SelectedOption = mode == i;
            button.AccessibleName = modes[i];
            button.AccessibleDescription = mode == i ? "Tipo selecionado" : "Selecionar este tipo";
            button.ForeColor = i == mode ? Blue : Ink;
            if (i == mode) { button.FlatAppearance.BorderSize = 1; button.FlatAppearance.BorderColor = Blue; }
        }
        var groups = settings.Where(s => !s.Separate).GroupBy(x => x.Title).ToArray();
        var list = Grid(mode == 1, 225, 312, ("Recurso", 300), ("Ação", 165), ("Efeito", 400));
        list.AccessibleName = mode == 1 ? "Marque os recursos para limitar ou desativar" : "Ações do tipo selecionado";
        foreach (var group in groups)
        {
            var item = group.First();
            var row = new ListViewItem([Resource(item) + (Profiles.Optional(item) ? " · opcional" : ""), "", ""]);
            if (mode == 1) row.Checked = group.All(Wanted);
            row.UseItemStyleForSubItems = false;
            list.Items.Add(row);
        }
        var resume = Txt("", 660, 541, 262, 30, 9.5f, Soft);
        resume.TextAlign = ContentAlignment.MiddleRight;
        var notice = Txt("", 26, 570, 896, 28, 9.5f, Soft);
        status.Width = S(226);
        Btn("Desfazer itens", 260, 617, 139, RestoreItems).Enabled = settings.Any(s => history.Changes.ContainsKey(s.Id));
        Preview preview = null!;
        Btn("Ver detalhes", 409, 617, 150, () => Review(modes[mode] + " · todas as ações", Explain(preview)), symbol: Symbols.Info);
        Btn("Restaurar", 569, 617, 132, () => ApplySettings(true, preview), symbol: Symbols.Undo);
        var apply = Btn("Aplicar otimização", 711, 617, 211, () => ApplySettings(false, preview), true, symbol: Symbols.Accept);
        Check("Não reabrir aplicativos da sessão anterior ao entrar no Windows", 26, 541, 635, restart, value => { restart = value; RefreshChoice(); });
        void RefreshChoice()
        {
            preview = CurrentPlan();
            var extra = Maximum.Ordered(preview).ToArray();
            notice.Text = mode==2 ? "87 ajustes + opção 1 do BAT. Integral pode parar serviços, restringir atualizações, apagar temporários e alterar o Defender." :
                extra.Length>0 ? "A troca desfaz as alterações do Máximo nesta conta e no PC. Confira as restrições e os detalhes." :
                "Nenhum aplicativo será removido. Defender, atualizações, serviços e programas de inicialização serão mantidos.";
            notice.ForeColor = extra.Length>0 ? Alert : Soft;
            for (int i = 0; i < groups.Length; i++)
            {
                var decision = Grouped(groups[i], preview);
                var row = list.Items[i];
                row.SubItems[1].Text = ActionName(decision);
                row.SubItems[1].ForeColor = Tone(decision);
                row.SubItems[2].Text = decision.Kind == ActionKind.Keep && Profiles.Optional(decision.Item) ? "Disponível em Personalizado." : Effect(decision);
                row.SubItems[2].ForeColor = Soft;
                row.ToolTipText = decision.Item.Title + "\r\n" + decision.Item.Impact + (decision.Reason == "" ? "" : "\r\n" + decision.Reason);
            }
            list.BeginUpdate();
            list.ReadOnlyRows.Clear();
            while (list.Items.Count>groups.Length) list.Items.RemoveAt(list.Items.Count-1);
            foreach (var d in extra)
            {
                var item = LegacyCatalog.Find(d.Item)!;
                string scope = item.Machine ? "PC" : "Conta";
                string effect = d.Kind is ActionKind.Skipped or ActionKind.Protected ? d.Reason : d.Kind==ActionKind.Restore ?
                    "Recupera o valor anterior ao Máximo." : d.Item.Impact;
                if (d.Item==Delivery.Policy.Setting && d.Kind==ActionKind.Apply)
                    effect = "Só desliga o P2P. O DoSvc continua disponível para downloads.";
                var row = new ListViewItem([scope+" · "+d.Item.Title,
                    d.Kind==ActionKind.Apply ? (item.Machine ? "Aplicar · admin" : "Aplicar") : ActionName(d),effect])
                {
                    Tag = item, UseItemStyleForSubItems = false,
                    ToolTipText = $"{item.Module} · {scope} · {d.Item.Name}\r\n{effect}"
                };
                row.SubItems[1].ForeColor = item.Advanced && d.Kind==ActionKind.Apply ? Alert : Tone(d);
                row.SubItems[2].ForeColor = Soft;
                if (mode==1) list.ReadOnlyRows.Add(row);
                list.Items.Add(row);
            }
            if (mode==2)
                foreach (string action in MaximumLegacy.Actions)
                    list.Items.Add(new ListViewItem(["BAT · opção 1","Integral",action])
                        { ForeColor=Alert, ToolTipText=action, Tag=action });
            list.EndUpdate();
            var session = preview.Decisions["restart"];
            resume.Text = ActionName(session);
            resume.ForeColor = Tone(session);
            int changes = groups.Count(g => g.Any(s => preview.Changes.Any(c => c.Item.Id == s.Id && c.From != c.To)))
                + (preview.Changes.Any(c => c.Item.Id == "restart" && c.From != c.To) ? 1 : 0)
                + preview.Changes.Count(c=>!Maximum.Standard(c.Item) && c.From!=c.To);
            bool matches = history.Matches(CurrentChoice());
            bool ready = matches && !preview.HasWrites && !preview.Partial && !history.Incomplete && preview.Changes.Count == 0;
            int preserved = preview.ProtectedCount;
            bool protectedOnly = matches && preserved>0 && !preview.Partial && preview.Changes.Count==0;
            saved.Text = history.TypeName == null ? "Nenhum tipo salvo" :
                protectedOnly ? $"{history.TypeName} · {preserved} "+(preserved==1?"serviço protegido":"serviços protegidos") :
                ready ? (mode==2 ? "Ajustes conferidos · " : "Aplicado · ") + history.TypeName :
                history.Incomplete ? "Última aplicação parcial · " + history.TypeName : "Última escolha · " + history.TypeName;
            saved.ForeColor = protectedOnly ? Alert : ready ? Green : history.Incomplete ? Alert : Soft;
            apply.Enabled = mode==2 || !ready;
            apply.Text = mode==2 ? "Aplicar Máximo" : ready ? (preserved>0 ? "Sem pendências" : "Já aplicado") :
                preview.Partial && !preview.HasWrites ? "Ver restrições" :
                !preview.HasWrites && preserved>0 ? "Salvar escolha" : "Aplicar otimização";
            status.ForeColor = preview.Partial || preserved>0 ? Alert : Green;
            status.Text = preview.Partial ? $"{changes} mudanças · há restrições" : protectedOnly ? "Nenhuma mudança pendente" :
                preserved>0 ? $"{changes} "+(changes==1?"mudança":"mudanças")+$" · {preserved} "+(preserved==1?"protegido":"protegidos") :
                ready ? "Valores conferidos." : changes == 0 ?
                "Sem alterações necessárias." : $"{changes} " + (changes == 1 ? "mudança" : "mudanças") + " · 10 a 20 s";
        }
        list.ItemCheck += (_, e) =>
        {
            if (e.Index>=groups.Length) { e.NewValue=e.CurrentValue; return; }
            foreach (var setting in groups[e.Index])
                if (e.NewValue == CheckState.Checked) custom.Add(setting.Id); else custom.Remove(setting.Id);
            RefreshChoice();
        };
        RefreshChoice();
    }
    Choice CurrentChoice(bool restore = false) => new(restore ? "Restaurar" : modes[mode],
        restore ? [] : settings.Where(Wanted).Select(s => s.Id)
            .Concat(mode==2 ? Maximum.Extras.Select(x=>x.Setting.Id) : []).ToArray(), restore);
    Preview CurrentPlan(bool restore = false)
    {
        bool enable = mode==2 && !restore;
        var pc = Maximum.Scope(true,enable,history.MaximumId,out _);
        var account = Maximum.Scope(false,enable,history.MaximumId,out _);
        var projected = new Planner(new UserRegistry(pc),history,Backups.Save);
        var result = projected.Plan(settings,CurrentChoice(restore).Selected.ToHashSet(),restore);
        result.Include(account);
        result.Include(pc);
        return result;
    }
    static string Resource(Setting item) => item.Id switch
    {
        "edgeStart" => "Inicialização acelerada do Edge",
        "edgeBg" => "Edge em segundo plano",
        "widgets" => "Widgets na barra de tarefas",
        "motion" => "Animações de janelas",
        "glass" => "Transparência",
        "restart" => "Reabertura dos aplicativos ao entrar",
        _ => item.Title.Replace("Limitar ", "")
    };
    static Decision Grouped(IEnumerable<Setting> group, Preview plan) => group.Select(s => plan.Decisions[s.Id])
        .OrderBy(x => x.Kind switch { ActionKind.Skipped => 0, ActionKind.Restore or ActionKind.Apply => 1, _ => 2 }).First();
    static string ActionName(Decision row) => row.Kind switch
    {
        ActionKind.Keep => "Manter",
        ActionKind.Restore => "Restaurar",
        ActionKind.Already => "Já configurado",
        ActionKind.Enforced => "Definido por política",
        ActionKind.Protected => "Protegido",
        ActionKind.Skipped => "Não alterar",
        _ => row.Item.Id switch
        {
            "widgets" => "Ocultar",
            "motion" => "Reduzir",
            "edgeBg" => "Limitar",
            _ when row.Item.Id.StartsWith("bg.") => "Limitar",
            _ => "Desativar"
        }
    };
    static string Effect(Decision row) => row.Kind switch
    {
        ActionKind.Keep => "Mantém a configuração atual.",
        ActionKind.Restore => "Volta ao valor anterior registrado.",
        ActionKind.Already or ActionKind.Enforced => row.Item.Id switch
        {
            "edgeStart" => "O Edge já está sem inicialização acelerada.",
            "edgeBg" => "A execução do Edge em segundo plano já está limitada.",
            "widgets" => "Os Widgets já estão ocultos na barra de tarefas.",
            "motion" => "As animações de minimizar e restaurar já estão desligadas.",
            "glass" => "A transparência já está desativada.",
            "restart" => "Os aplicativos da última sessão não serão reabertos.",
            _ => "A atividade em segundo plano já está limitada."
        },
        ActionKind.Skipped => row.Reason,
        _ => row.Item.Impact
    };
    Color Tone(Decision row) => row.Kind switch
    {
        ActionKind.Skipped or ActionKind.Protected => Alert,
        ActionKind.Keep => Soft,
        ActionKind.Already or ActionKind.Enforced => Green,
        _ => Blue
    };
    string Explain(Preview plan, bool restore = false)
    {
        var lines = settings.GroupBy(x => x.Title).Select(group =>
        {
            var d = Grouped(group, plan);
            var details = plan.Changes.Where(c => group.Any(s => s.Id == c.Item.Id))
                .Select(c => $"    {c.Item.Name} · {c.From?.Data ?? "ausente"} → {c.To?.Data ?? "ausente"}");
            return string.Join("\r\n", new[] { ActionName(d) + " · " + Resource(d.Item), "    " + Effect(d) }.Concat(details));
        });
        var extra = Maximum.Details(plan);
        string intro = extra.Length==0 ? "" :
            (mode==2 && plan.Decisions.Values.Any(d=>!Maximum.Standard(d.Item) && d.Kind!=ActionKind.Restore) ? MaximumRisk : MaximumUndo)
            + "\r\nOs itens do PC exigem confirmação administrativa. A tabela descreve a etapa de ajustes do Winimize.\r\n\r\n";
        if (plan.Changes.Any(c=>Delivery.Relevant(c.Item) && c.From!=c.To))
            intro = Delivery.Notice(plan)+intro;
        if (mode==2 && !restore) intro = MaximumLegacy.Warning + "\r\n\r\nSó ajustes mantém as proteções da tabela e não executa o BAT.\r\n\r\n" + intro;
        return intro + (extra.Length==0 ? "" : extra+"\r\n\r\n") + string.Join("\r\n\r\n", lines) +
            "\r\n\r\nAplicativos instalados, inicialização individual, firewall e tarefas permanecem como estão." +
            "\r\n\r\nOs ajustes persistem após reiniciar. O Windows, o administrador ou você podem alterá-los depois. Não há reaplicação automática.";
    }
    internal Form MaximumDialog(Preview plan)
    {
        var dialog = BuildDialog("Máximo · revisar e aplicar", Explain(plan) +
            "\r\n\r\nA aplicação pode substituir uma comparação pendente. Faça backup antes de continuar.", "Integral");
        var bar = dialog.Controls.OfType<SurfacePanel>().Single();
        Btn("Só ajustes", 16, 22, 126, () => dialog.DialogResult = DialogResult.Yes, false, 36, bar);
        return dialog;
    }
    void ApplySettings(bool restore, Preview shown)
    {
        var choice = CurrentChoice(restore);
        var plan = CurrentPlan(restore);
        if (!restore && !SamePlan(plan, shown))
        {
            Warn("Uma configuração mudou. Confira a lista atualizada antes de aplicar.");
            Render();
            return;
        }
        var pendingAtReview = Reports.Waiting?.Id;
        if (restore)
        {
            if (plan.Changes.Count == 0 && history.TypeName == null)
            {
                Review("Restaurar", "Não há mudanças registradas para desfazer.\r\n" + plan.Describe());
                return;
            }
            if (!Review("Restaurar ajustes", "Só os valores registrados pelo Winimize serão restaurados. Ações adicionais do BAT e Inicialização ficam de fora.\r\n\r\n" + Explain(plan,true), "Restaurar")) return;
        }
        bool integral = false;
        if (!restore && mode==2)
        {
            using var dialog = MaximumDialog(plan);
            var decision = dialog.ShowDialog(this);
            if (decision is not (DialogResult.OK or DialogResult.Yes)) return;
            integral = decision==DialogResult.OK;
            if (integral && (!Local.Admin || LegacyValues.Managed()))
            {
                Warn("A execução integral exige administrador e um computador sem gerenciamento externo.");
                return;
            }
        }
        if (!integral && plan.Partial && !plan.HasWrites)
        {
            Review("Nenhum ajuste disponível", Explain(plan));
            return;
        }
        if (!restore && mode!=2 && plan.HasWrites && !Review("Confirmar otimização", Explain(plan) +
            "\r\n\r\nMedição inicial de 10 a 20 s. Reinicie quando quiser para comparar." +
            (Reports.Waiting == null ? "" : " A comparação pendente será substituída."), "Aplicar")) return;
        if (restore && plan.HasWrites && Reports.Waiting != null &&
            !Review("Medição pendente", "Restaurar cancelará a comparação atual.", "Continuar")) return;
        bool measure = !restore && (integral || plan.HasWrites);
        _ = Run(measure ? "Medindo por 10 a 20 s…" : "Gravando escolhas…", async () =>
        {
            Reading? before = null;
            string warning = "";
            if (measure)
            {
                try { before = await Meter.Sample(); }
                catch (Exception e) { warning = "Medição indisponível. " + e.Message; }
            }
            if ((Reports.Waiting?.Id is string otherId && pendingAtReview != otherId) || !SamePlan(plan, CurrentPlan(restore)))
            {
                Warn("Uma configuração mudou durante a medição. Nada foi aplicado. Confira a lista atualizada.");
                return;
            }
            var log = await ApplyReviewed(plan,restore);
            if (log==null) return;
            if (integral)
            {
                status.Text = "Executando opção 1 do BAT…";
                log.InsertRange(0,await MaximumLegacy.Apply());
            }
            foreach (var group in plan.Changes.Where(c => c.Item.Id.StartsWith("bg.")).GroupBy(c => c.Item.Title))
                if (group.Any(c => log.Any(x => x.StartsWith("Falha · " + c.Item.Title))) &&
                    group.Any(c => log.Any(x => x.StartsWith("OK · ") && x.EndsWith(c.Item.Title))))
                    log.Add(group.Key + " · ajuste parcial. Use Desfazer itens para revisar o grupo.");
            var check = CurrentPlan(restore);
            if (!integral && check.Changes.Any(c=>c.Item==Delivery.Policy.Setting && !c.Restore) &&
                plan.Changes.Any(c=>c.Item==Delivery.Service && !c.Restore))
                log.Add("O serviço foi mantido. Revise o Máximo para aprovar a alternativa de desligar apenas o P2P.");
            bool partial = plan.Partial || check.Partial || check.HasWrites || log.Any(x=>x.StartsWith("Falha"));
            history.Remember(choice,partial);
            Backups.Save(history);
            if (check.HasWrites && !log.Any(x=>x.StartsWith("Falha")))
                log.Add("A verificação final encontrou uma diferença. Confira o estado em Otimização.");
            if (restore && !partial) { mode = 0; restart = false; }
            bool changed = integral || log.Any(x => x.StartsWith("OK"));
            var title = partial ? "Aplicação parcial" : restore ? "Ajustes restaurados" : changed ? "Otimização aplicada" : "Escolha salva";
            var protectedItems = Maximum.Ordered(check).Where(d=>d.Kind==ActionKind.Protected).ToArray();
            string preserved = string.Join("\r\n",protectedItems.Select(d=>$"{d.Item.Name} · {d.Reason}"));
            var notes = integral ? check : plan;
            string result = title + " · " + choice.Kind + (integral ? " · Integral" : "") + "\r\n" +
                (partial ? "Confira os itens com restrições ou falhas." : restore ? "Histórico de alterações revertido." : changed ?
                "Os ajustes disponíveis foram gravados nos escopos indicados." : "Nenhuma alteração necessária nos itens disponíveis.") +
                (preserved.Length==0 ? "" : "\r\n\r\n"+preserved) +
                "\r\n\r\n" + string.Join("\r\n", log.Concat(notes.Filter(s=>notes.Decisions[s.Id].Kind!=ActionKind.Protected).Notes).Distinct());
            if (changed)
            {
                try
                {
                    var delivery = Delivery.ForVerification(plan,check);
                    if (integral)
                        delivery = new DeliveryCheck("4",delivery?.CheckPolicy==true,false);
                    if (before != null || delivery != null)
                    {
                        Reports.Schedule(before, result, plan.Changes.Where(c => !c.Restore &&
                            (Maximum.Standard(c.Item) ? history.Changes.GetValueOrDefault(c.Item.Id) is { Pending: false } :
                                check.Decisions.GetValueOrDefault(c.Item.Id)?.Kind==ActionKind.Already)).Select(c => c.Item.Id).ToArray(),delivery);
                        result = (delivery==null ? "Comparação agendada." :
                            "Verificação do DoSvc agendada. Confira o resultado em Relatório.") +
                            " Reinicie quando puder e entre na mesma conta.\r\n\r\n"+result;
                    }
                    else Reports.Cancel();
                }
                catch (Exception e) { warning = "Não foi possível agendar o relatório após reiniciar. " + e.Message; }
            }
            if (warning != "") result += "\r\n" + warning;
            RecordResult(result);
            Review(title, result);
        });
    }
    void RecordResult(string result)
    {
        try
        {
            Local.Save("resultado.json", result);
            var previous = Local.Read<string[]>("operacoes.json") ?? [];
            Local.Save("operacoes.json", previous.Prepend($"{DateTime.Now:g}\r\n{result}").Take(10).ToArray());
        }
        catch { Warn("Confira o resultado na tela. Não foi possível salvar o histórico informativo."); }
    }
    void RestoreItems()
    {
        var entries = settings.Where(x => history.Changes.ContainsKey(x.Id)).ToArray();
        if (entries.Length == 0) return;
        using var dialog = BuildDialog("Desfazer itens", string.Join("\r\n", Enumerable.Repeat(" ", 20)), "Revisar");
        var body = dialog.Controls.OfType<TextBox>().Single();
        var list = new CheckedListBox
        {
            Bounds = body.Bounds, BackColor = Surface, ForeColor = Ink, CheckOnClick = true, Font = Type(),
            IntegralHeight = false, BorderStyle = BorderStyle.None, DisplayMember = "Title", AccessibleName = "Ajustes para restaurar"
        };
        body.Visible = false;
        dialog.Controls.Add(list);
        foreach (var group in entries.GroupBy(x => x.Title))
        {
            var ids = group.Select(x => x.Id).ToArray();
            list.Items.Add(new UndoOption(Resource(group.First()) +
                (ids.Any(id => history.Changes[id].Pending) ? " · pendente" : ""), ids));
        }
        foreach (var group in entries.GroupBy(Category))
            list.Items.Add(new UndoOption("Categoria inteira · " + group.Key, group.Select(x => x.Id).ToArray()));
        foreach (var batch in entries.GroupBy(x => history.Changes[x.Id].Operation).Where(x => x.Key != Guid.Empty && x.Count() > 1))
            list.Items.Add(new UndoOption("Operação " + batch.Key.ToString("N")[..8] + " · " + string.Join(", ", batch.Select(Resource).Distinct()), batch.Select(x => x.Id).ToArray()));
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var idsToRestore = list.CheckedItems.Cast<UndoOption>().SelectMany(x => x.Ids).ToHashSet();
        if (idsToRestore.Count == 0) return;
        var targets = entries.Where(x => idsToRestore.Contains(x.Id)).ToArray();
        var plan = planner.Plan(targets, new HashSet<string>(), true);
        if (plan.Changes.Count == 0) { Review("Sem alterações", plan.Describe()); return; }
        static string Display(Value? v) => v?.Data ?? "ausente";
        string details = string.Join("\r\n", plan.Changes.Select(c => $"{Resource(c.Item)} · {c.Item.Name} · {Display(c.From)} → {Display(c.To)}"));
        if (!Review("Confirmar restauração", details + "\r\n" + string.Join("\r\n", plan.Notes) +
            (Reports.Waiting != null ? "\r\nAlterações cancelam a medição pendente." : ""), "Restaurar")) return;
        _ = Run("Restaurando itens…", () => RestoreSelected(plan,idsToRestore));
        static string Category(Setting s) => s.Id.StartsWith("bg.") ? "Segundo plano" : s.Id.StartsWith("edge") ? "Edge" :
            s.Id == "restart" ? "Sessão" : "Aparência";
    }
    async Task RestoreSelected(Preview plan, HashSet<string> idsToRestore)
    {
        var log = await Task.Run(() => planner.Apply(plan));
        if (log.Any(x => x.StartsWith("OK")))
        {
            history.Incomplete = true;
            foreach (var id in idsToRestore.Where(id => !history.Changes.ContainsKey(id)))
            {
                custom.Remove(id);
                if (id == "restart") restart = false;
            }
            history.Custom = custom.ToArray();
            history.Selected = history.Selected?.Where(id => !idsToRestore.Contains(id) || history.Changes.ContainsKey(id)).ToArray();
            Backups.Save(history);
            Reports.Cancel();
        }
        string result = string.Join("\r\n", log.Concat(plan.Notes));
        RecordResult(result);
        Review("Restauração por item", result);
    }
    sealed record UndoOption(string Title, string[] Ids);
    static bool SamePlan(Preview a, Preview b) => a.Changes.SequenceEqual(b.Changes) && a.Decisions.Values.SequenceEqual(b.Decisions.Values);
}
