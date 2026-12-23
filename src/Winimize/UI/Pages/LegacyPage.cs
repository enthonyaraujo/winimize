using System.Diagnostics;
namespace Winimize;

internal sealed partial class MainForm
{
    bool legacyTools, legacyRestore;
    void LegacyPage()
    {
        if (legacyTools) { ToolsPage(); return; }
        Txt(legacyRestore ? "Restaurar ajustes" : "Scripts originais",26,119,300,45,16,Ink,true);
        Btn("Energia e limpeza",331,124,176,() => { legacyTools = true; Render(); });
        Btn(legacyRestore ? "Ver todos" : "Restaurar itens",518,124,178,() => { legacyRestore = !legacyRestore; Render(); });
        Btn(adminView ? "Fechar" : "PC como admin",706,124,216,() =>
        {
            if (adminView) { Close(); return; }
            OpenMachine();
        });
        Txt(adminView ? "Todas as contas" : "Escopo da conta",333,170,140,32,9.5f,Soft);
        var list = Grid(true,210,325,("Ajuste",269),("Módulo",85),("Alcance",82),("Atual",88),("Estado",157),("Efeito",185));
        list.AccessibleName = "Ajustes dos scripts originais";
        var detail = Txt("Selecione uma linha para ver o efeito. As políticas são gravadas pelo Registro.",26,541,896,56,10,Soft);
        var values = new LegacyValues(adminView,smartDelivery:legacyRestore);
        History saved;
        bool broken = false;
        try { saved = values.Load(); }
        catch (Exception ex) { broken = true; saved = new(); detail.Text = ex.Message; detail.ForeColor = Alert; }
        var engine = new Planner(values,saved,values.Save);
        var catalog = legacyRestore ? LegacyCatalog.Items.Append(Delivery.Policy) : LegacyCatalog.Items;
        var entries = catalog.Where(x => !adminView || x.Machine)
            .Where(x => !legacyRestore || saved.Changes.ContainsKey(x.Setting.Id))
            .OrderBy(x => x.Module).ThenBy(x => x.Machine).ThenBy(x => x.Advanced).ToArray();
        Preview Plan(IEnumerable<Setting> items) => engine.Plan(items,items.Select(s=>s.Id).ToHashSet(),legacyRestore);
        var preview = Plan(entries.Where(x => x.Machine == adminView).Select(x => x.Setting));
        var pc = adminView ? values : new LegacyValues(true);
        foreach (var item in entries)
        {
            var s = item.Setting;
            var decision = preview.Decisions.GetValueOrDefault(s.Id);
            bool enabled = !broken && decision?.Kind is ActionKind.Apply or ActionKind.Restore;
            string state = item.Machine != adminView ? "Requer admin" :
                broken ? "Histórico inválido" : decision?.Kind switch
                {
                    ActionKind.Apply => item.Advanced ? "Avançado" : "Disponível",
                    ActionKind.Restore => "Restaurar",
                    ActionKind.Protected => "Protegido",
                    ActionKind.Already => saved.Changes.ContainsKey(s.Id) ? "Aplicado" : "Já configurado",
                    _ => "Preservado"
                };
            string current;
            try
            {
                var now = (item.Machine ? pc : values).Get(s);
                current = item.Module == "Serviços" ? now?.Data switch
                {
                    "2" => "Autom.", "3" => "Manual", "4" => "Desativ.", null => "Ausente", _ => "Especial"
                } : now?.Data ?? "Ausente";
                if (item.Module == "Serviços" && now == null) { enabled = false; state = "Indisponível"; }
                if (item.Machine != adminView && now == s.Target) state = "Já configurado";
                else if (item.Machine != adminView && now != null && pc.Protected(s)) state = "Protegido";
            }
            catch { current = "—"; state = "Indisponível"; enabled = false; }
            string reason = state=="Protegido" ? Planner.ProtectionReason+" " :
                decision?.Reason is {Length:>0} why ? why + ". " : "";
            var row = new ListViewItem([s.Title,item.Module,item.Machine?"PC":"Conta",current,state,s.Impact])
            {
                Tag = item, UseItemStyleForSubItems = false,
                ToolTipText = reason + s.Impact + "\r\n" + (item.Machine ? @"HKLM\" : @"HKCU\") + s.Path + "\\" + (item.Module=="Serviços" ? "Start" : s.Name) +
                    " · alvo original " + s.Target.Data + " · " + item.Source
            };
            row.SubItems[4].ForeColor = enabled ? item.Advanced ? Alert : Blue : state is "Aplicado" or "Já configurado" ? Green : Soft;
            if (!enabled) list.ReadOnlyRows.Add(row);
            list.Items.Add(row);
        }
        int x = 26;
        foreach (string module in new[]{"GPEDIT","Jogos","Serviços"})
        {
            var first = list.Items.Cast<ListViewItem>().FirstOrDefault(r=>((LegacyItem)r.Tag!).Module==module);
            Btn(module,x,170,94,() =>
            {
                list.Focus();
                first!.Selected = first.Focused = true;
                list.TopItem = first;
            },h:31).Enabled = first != null;
            x += 100;
        }
        if (entries.Length == 0 && !broken) detail.Text = "Não há ajustes dos scripts para restaurar neste escopo.";
        list.SelectedIndexChanged += (_,_) => { if (!broken && list.SelectedItems.Count > 0) detail.Text = list.SelectedItems[0].ToolTipText; };
        status.Width = S(240);
        Btn(adminView ? "Atualizar" : "Voltar",275,617,116,() => { if (adminView) Render(); else Navigate(6); });
        Btn("Executar scripts",402,617,175,LegacyFiles);
        Btn("Detalhes",588,617,119,() =>
        {
            if (list.SelectedItems.Count == 0) { Warn("Selecione um ajuste."); return; }
            var row = list.SelectedItems[0];
            Review(row.Text,row.ToolTipText + "\r\n\r\nO valor no Registro não comprova que esta edição do Windows usa a política.");
        });
        var apply = Btn(legacyRestore ? "Revisar restauração" : "Revisar seleção",718,617,204,Apply,true);
        var eligible = list.Items.Cast<ListViewItem>().Where(r => !list.ReadOnlyRows.Contains(r)).ToArray();
        var toggle = Btn("Marcar todos",765,170,157,() =>
        {
            bool mark = eligible.Any(r => !r.Checked);
            list.BeginUpdate();
            try { foreach (var row in eligible) row.Checked = mark; }
            finally { list.EndUpdate(); }
        },h:31);
        toggle.Enabled = eligible.Length > 0;
        void Count(int n)
        {
            status.Text = $"{n} marcados";
            toggle.Text = n > 0 && n == eligible.Length ? "Desmarcar todos" : "Marcar todos";
            apply.Enabled = n > 0;
        }
        Count(0);
        list.ItemCheck += (_,e) =>
        {
            if (list.ReadOnlyRows.Contains(list.Items[e.Index])) { e.NewValue = e.CurrentValue; return; }
            Count(list.CheckedItems.Count + (e.NewValue == CheckState.Checked ? 1 : -1));
        };
        void Apply()
        {
            var selected = list.CheckedItems.Cast<ListViewItem>().Where(r=>!list.ReadOnlyRows.Contains(r))
                .Select(r=>((LegacyItem)r.Tag!).Setting).ToArray();
            if (selected.Length == 0) return;
            var plan = Plan(selected);
            if (plan.Changes.Count != selected.Length || plan.Changes.Any(c=>!preview.Changes.Contains(c)))
            {
                Warn("O estado mudou. Revise os ajustes novamente."); Render(); return;
            }
            string summary = string.Join("\r\n\r\n",plan.Changes.Select(c =>
                $"{c.Item.Title} · {c.Item.Name} · {c.From?.Data ?? "ausente"} → {c.To?.Data ?? "ausente"}\r\n{c.Item.Impact}"));
            string warning = !legacyRestore && selected.Any(s=>LegacyCatalog.Find(s)!.Advanced)
                ? "Atenção aos itens avançados. Confira as consequências de cada mudança abaixo.\r\n\r\n" : "";
            if (selected.Any(s=>LegacyCatalog.Find(s)!.Module=="Serviços"))
                warning += "Apenas o tipo de início dos serviços será alterado. Serviços em uso não serão encerrados.\r\n\r\n";
            if (!Review(legacyRestore ? "Confirmar restauração" : "Confirmar seleção",
                warning + (adminView ? "Todas as contas" : "Sua conta") + " · ajustes persistentes. O efeito depende da versão do Windows. Reinicie se necessário.\r\n\r\n" +
                summary, legacyRestore ? "Restaurar" : "Aplicar")) return;
            _ = Run(legacyRestore ? "Restaurando ajustes…" : "Gravando ajustes…", async () =>
            {
                if (!SamePlan(plan,Plan(selected))) { Warn("Estado alterado durante a revisão."); return; }
                var log = await Task.Run(() => engine.Apply(plan));
                string result = string.Join("\r\n",log.Concat(plan.Notes));
                if (!adminView) RecordResult(result);
                Review("Resultado da gravação",result);
            });
        }
    }
    internal Form BuildOriginalDialog()
    {
        var dialog = BuildDialog("Executar scripts originais",string.Join("\r\n",Enumerable.Repeat(" ",40)),null);
        var body = dialog.Controls.OfType<TextBox>().Single();
        var files = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Type(), AccessibleName = "Arquivo original" };
        files.SetBounds(body.Left,body.Top,body.Width-S(196),S(32));
        var run = Btn(adminView ? "Revisar execução" : "Abrir como admin",0,0,181,()=>dialog.DialogResult=DialogResult.OK,false,32,dialog);
        run.Location = new Point(body.Right-run.Width,body.Top);
        var alert = Txt("",0,0,1,1,9.5f,Alert,true,dialog);
        alert.SetBounds(body.Left,body.Top+S(36),body.Width,S(48));
        body.SetBounds(body.Left,body.Top+S(90),body.Width,body.Height-S(90));
        body.ScrollBars = ScrollBars.Both;
        body.WordWrap = false;
        dialog.Controls.Add(files);
        files.Items.AddRange(LegacyCatalog.Files);
        files.SelectedIndexChanged += (_,_) =>
        {
            run.Enabled = files.SelectedIndex is 0 or 1 or 2;
            alert.Text = files.SelectedIndex switch
            {
                0 => "Menu completo do BAT. Pode alterar exclusões do Defender e apagar arquivos. Sem backup automático.",
                1 or 2 => "O lançador aplica o PowerShell inteiro após confirmação. Pode substituir políticas e restringir atualizações.",
                _ => "Guia de referência dos scripts originais."
            };
            body.Text = LegacyCatalog.Read(LegacyCatalog.Files[files.SelectedIndex]).ReplaceLineEndings();
            body.Select(0,0); body.ScrollToCaret();
        };
        files.SelectedIndex = originalIndex;
        return dialog;
    }
    void LegacyFiles()
    {
        using var dialog = BuildOriginalDialog();
        var files = dialog.Controls.OfType<ComboBox>().Single();
        if (dialog.ShowDialog(this) != DialogResult.OK || files.SelectedIndex is < 0 or > 2) return;
        if (!adminView) { OpenOriginals(files.SelectedIndex); return; }
        var script = files.SelectedIndex == 0 ? OriginalScript.Menu : OriginalScript.Policies;
        if (!Review("Confirmar execução integral",OriginalScripts.Warning(script),
            script == OriginalScript.Menu ? "Abrir menu" : "Executar")) return;
        _ = Run("Aguardando o script…",async () =>
        {
            int exit = await OriginalScripts.Run(script);
            Review("Script encerrado",$"Código de saída {exit}. O script pode omitir erros. Confira os valores na tabela atualizada.");
        });
    }
    int originalIndex;
    void OpenOriginals(int index) => _ = Run("Revisando scripts…",async () =>
    {
        try
        {
            using var helper = Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--originais " + index)
                { UseShellExecute=true, Verb="runas" });
            if (helper != null) await helper.WaitForExitAsync();
        }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { }
    });
}
