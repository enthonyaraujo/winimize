using System.Diagnostics;
namespace Winimize;

internal sealed partial class MainForm
{
    Inventory? inventory;
    readonly HashSet<AppItem> chosen = [];
    bool showAbsent = true, waitingForApps;
    CancellationTokenSource? appRead;
    DateTime appChecked;
    string? appError;
    void EnterApps(bool refresh = false)
    {
        if (adminView || appRead != null) return;
        if (!refresh && inventory is { PreviewOnly:false } && DateTime.UtcNow - appChecked < TimeSpan.FromMinutes(5)) return;
        _ = LoadAccountApps();
    }
    async Task LoadAccountApps()
    {
        using var job = appRead = new();
        appError = null;
        if (appSummary != null && !appSummary.IsDisposed) appSummary.Text="Consultando o Windows…";
        UpdateLoading();
        bool current() => !IsDisposed && !Disposing && job == appRead && !job.IsCancellationRequested;
        void update()
        {
            if (current() && tab == 3 && !busy) Render();
        }
        try
        {
            var final = Task.Run(() => AppInventory.Current(job.Token), job.Token);
            if (inventory == null)
            {
                try
                {
                    var preview = await Task.Run(AppInventory.Preview, job.Token);
                    if (current() && !final.IsCompleted) inventory = preview;
                }
                catch (Exception) { /* Fall through to the authoritative query. */ }
            }
            update();
            var complete = await final;
            if (!current()) return;
            inventory = complete;
            appChecked = DateTime.UtcNow;
            chosen.RemoveWhere(x => !Catalog.Inspect(x, complete).Selectable);
        }
        catch (OperationCanceledException) when (job.IsCancellationRequested) { }
        catch (Exception)
        {
            if (current()) appError = "Falha na consulta. Tente atualizar a lista.";
        }
        finally
        {
            if (current())
            {
                appRead = null;
                if (tab == 3 && !busy) Render();
            }
        }
    }
    async Task ScanApps()
    {
        inventory = null;
        try
        {
            inventory = await Scripts.Query<Inventory>("Inventory", "all");
            chosen.RemoveWhere(x => !Catalog.Inspect(x, inventory).Selectable);
        }
        catch { chosen.Clear(); throw; }
    }
    async Task OpenAdmin(string selection)
    {
        if (waitingForApps) return;
        waitingForApps = true;
        if (appSummary != null) appSummary.Text = "Aguardando a janela de administrador…";
        UpdateLoading();
        try
        {
            using var helper = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--aplicativos " + selection) { UseShellExecute = true, Verb = "runas" });
            if (helper == null) return;
            await helper.WaitForExitAsync();
            if (IsDisposed || Disposing) return;
            InvalidateHardware();
            appRead?.Cancel();
            appRead = null;
            inventory = null;
            chosen.Clear();
            appChecked = default;
        }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { }
        catch (Exception e) { if (!IsDisposed) Warn(e.Message); }
        finally
        {
            waitingForApps = false;
            if (!IsDisposed && !Disposing && tab == 3 && !busy) { Render(); EnterApps(); }
        }
    }
    void KeptApps()
    {
        if (inventory == null) return;
        (string name, string id)[] kept = [
            ("Calculadora","Microsoft.WindowsCalculator"),("Câmera","Microsoft.WindowsCamera"),
            ("Fotos","Microsoft.Windows.Photos"),("Clipchamp","Clipchamp.Clipchamp"),
            ("Paint","Microsoft.Paint"),("Media Player moderno","Microsoft.ZuneMusic"),
            ("Microsoft Store","Microsoft.WindowsStore"),("Bloco de Notas","Microsoft.WindowsNotepad")
        ];
        Review("Fora da lista de remoção", "Estes oito aplicativos são apenas para consulta. A ausência não informa quando ou por que o aplicativo saiu.\r\n\r\n" +
            string.Join("\r\n", kept.Select(x => x.name + " · " + Catalog.Status(new(x.name, "", x.id), inventory))));
    }

    void AppsPage()
    {
        Txt("Aplicativos do Windows", 26, 119, 365, 45, 16, Ink, true);
        Btn("Marcar instalados", 415, 124, 180, () =>
        {
            if (inventory != null) chosen.UnionWith(Catalog.Bulk(inventory));
            Render();
        }, symbol: Symbols.List).Enabled = inventory != null && Catalog.Bulk(inventory).Any();
        Btn("Limpar seleção", 605, 124, 155, () => { chosen.Clear(); Render(); }, symbol: Symbols.Close);
        Btn(appRead != null ? "Atualizando…" : "Atualizar lista", 770, 124, 152, () =>
        {
            if (adminView) _ = Run("Consultando todas as contas…", ScanApps);
            else EnterApps(true);
        }, true, symbol: Symbols.Refresh).Enabled = appRead == null;
        var rows = Catalog.All.Select(item => (item, state: Catalog.Inspect(item, inventory))).ToArray();
        int present = rows.Count(r => r.state.Present), absent = rows.Count(r => r.state.Absent);
        string summary = waitingForApps ? "Aguardando a janela de administrador…" :
            appError ?? (inventory == null ? "Consultando o Windows…" :
            inventory.PreviewOnly ? $"{present} detectados · verificando permissões…" :
            appRead!=null ? "Atualizando a lista de aplicativos…" :
            $"{present} presentes    /    {absent} ausentes    /    {rows.Length - present - absent} outros estados");
        appSummary = Txt(summary, 26, 169, 490, 36, 10, Soft, true);
        Check("Mostrar ausentes", 548, 172, 183, showAbsent, v => { showAbsent = v; Render(); });
        Btn("Fora da remoção (8)", 742, 171, 180, KeptApps, false, 31).Enabled = inventory != null;
        var list = Grid(true, 215, 322, ("Aplicativo", 234), ("Estado", 165), ("Alcance", 212), ("Impacto", 255));
        list.AccessibleName = "Aplicativos. Marque para remover.";
        foreach (var (item, state) in rows.Where(x => showAbsent || !x.state.Absent).OrderBy(x => x.state.Present && x.state.Selectable ? 0 : x.state.Present ? 1 : x.state.Selectable ? 2 : x.state.Absent ? 3 : 4).ThenBy(x => x.item.Name))
        {
            var row = new ListViewItem([item.Name, state.Presence, state.Scope, item.Impact])
            {
                Tag = item,
                Checked = state.Selectable && chosen.Contains(item),
                ToolTipText = state.Presence + " · " + state.Scope + "\r\n" + item.Impact,
                ForeColor = state.Selectable ? Ink : Soft,
                UseItemStyleForSubItems = false
            };
            row.SubItems[1].ForeColor = state.Present ? Green : state.Absent ? Soft : Alert;
            if (!state.Selectable) list.ReadOnlyRows.Add(row);
            list.Items.Add(row);
        }
        status.Width = S(382);
        void Count() => status.Text = chosen.Count + " para remover" + (inventory == null ? "" : "   /   " + inventory.Scope);
        Count();
        list.ItemCheck += (_, e) =>
        {
            var a = (AppItem)list.Items[e.Index].Tag!;
            if (!Catalog.Inspect(a, inventory).Selectable) { e.NewValue = e.CurrentValue; return; }
            if (e.NewValue == CheckState.Checked) chosen.Add(a); else chosen.Remove(a);
            Count();
        };
        Txt("Marque apenas o que deseja remover. A remoção pode apagar dados locais e não é desfeita ao restaurar os ajustes.", 26, 551, 890, 34, 10, Alert);
        void Details()
        {
            if (list.SelectedItems.Count == 0) { Warn("Selecione uma linha."); return; }
            var item = (AppItem)list.SelectedItems[0].Tag!;
            var detail = item.Impact + "\r\n\r\n" + (inventory == null ? "Consulte a instalação para identificar pacotes." : Catalog.Status(item, inventory) + "\r\n" + Catalog.Scopes(item, inventory) + "\r\n" + string.Join("\r\n", Catalog.Resolve(item, inventory)));
            if (item.Name == "Office 365 completo") detail += "\r\nPara MSI ou Clique para Executar, desinstale a suíte inteira pelo Windows. Isso afeta as contas que a usam. Não cancela a assinatura.\r\n" + Products();
            if (item.Name == "Microsoft Edge") detail += "\r\nSe Desinstalar estiver indisponível na região ou edição atual, use as opções de segundo plano em Otimização. Não remova o WebView2.";
            if (item.Name == "OneDrive") detail += "\r\nVerifique todas as contas do OneDrive. A ferramenta não consegue validar arquivos pendentes ou apenas na nuvem.";
            if (item.Guide != null && !adminView)
            {
                if (Review(item.Name, detail + "\r\n\r\nAbrir as Configurações para revisar manualmente?", "Abrir")) Open(item.Guide);
            }
            else Review(item.Name, detail + (item.Guide == null ? "" : "\r\nAbra os detalhes na janela normal para rever nas Configurações."));
        }
        list.DoubleClick += (_, _) => Details();
        Btn("Detalhes", 415, 617, 116, Details, symbol: Symbols.Info);
        Btn("Prévia", 541, 617, 118, () => ReviewApps(false), symbol: Symbols.View);
        Btn(adminView ? "Revisar remoção" : "Revisar todas as contas", 669, 617, 253, () =>
        {
            if (adminView) { ReviewApps(true); return; }
            if (!Review("Revisar como administrador", "Uma janela separada fará o inventário de todas as contas e recursos opcionais. A remoção exige outra confirmação.", "Continuar")) return;
            string selection = string.Concat(Catalog.All.Select(x => chosen.Contains(x) ? "1" : "0"));
            _ = OpenAdmin(selection);
        }, true, symbol: Symbols.Shield);
    }
    string Products() => "\r\nProdutos registrados no Windows (inclui programas independentes)\r\n" + string.Join("\r\n", inventory?.Products ?? []);
    void ReviewApps(bool remove)
    {
        if (inventory == null) { Warn("Consulte a instalação primeiro."); return; }
        var selected = Catalog.All.Where(x => chosen.Contains(x) && Catalog.Inspect(x, inventory).Selectable).ToArray();
        if (selected.Length == 0) { Warn("Marque os aplicativos que deseja remover."); return; }
        var targets = selected.SelectMany(x => Catalog.Resolve(x, inventory)).Distinct().ToArray();
        string info = "Salve o trabalho e encerre as outras sessões. Notas, credenciais de aplicativos, mensagens e dados locais podem ser perdidos. A reinstalação pela Store ou Recursos opcionais depende da disponibilidade e não recupera dados.\r\n" +
            (remove ? "Pacotes compatíveis serão removidos de todas as contas e retirados da instalação padrão de novas contas. Recursos opcionais afetam todo o computador. Itens manuais ficam pendentes." : "Prévia sem alterações. A análise completa exige a revisão de todas as contas.") +
            "\r\n\r\n" + targets.Length + " alvos automáticos\r\n" + string.Join("\r\n\r\n", selected.Select(x =>
                x.Name + " · " + Catalog.Status(x, inventory) + "\r\n" + x.Impact + "\r\n" + string.Join(", ", Catalog.Resolve(x, inventory)))) + Products();
        if (!remove || targets.Length == 0 || !adminView || !Local.Admin) { Review("Prévia da seleção", info); return; }
        if (!Review("Remoção permanente · todas as contas", info, "Remover", true)) return;
        if (targets.Any(x => x.StartsWith("cap:") || x.StartsWith("feature:")) &&
            !Review("Recursos compartilhados", "Confirme que nenhuma conta precisa dos idiomas, recursos de acessibilidade e ferramentas abaixo. Componentes do Windows podem exigir reinicialização.\r\n\r\n" +
                string.Join("\r\n", targets.Where(x => x.Contains(':'))), "Confirmar")) return;
        _ = Run("Verificando e removendo os itens confirmados…", async () =>
        {
            var prior = inventory;
            await ScanApps();
            if (selected.Any(x => !Catalog.Inspect(x, inventory).Selectable || Catalog.Status(x, prior) != Catalog.Status(x, inventory!) || Catalog.Scopes(x, prior) != Catalog.Scopes(x, inventory!) || !Catalog.Resolve(x, prior).SequenceEqual(Catalog.Resolve(x, inventory!))))
                throw new InvalidOperationException("O inventário mudou. Revise novamente.");
            status.Text = "Removendo aplicativos…";
            var log = await Scripts.Run("RemoveApps", string.Join('|', targets), 1800);
            inventory = null;
            chosen.Clear();
            string verified;
            try
            {
                status.Text = "Conferindo a remoção…";
                await ScanApps();
                verified = string.Join("\r\n", selected.Select(x => Catalog.AfterRemoval(x, prior, inventory!)));
            }
            catch { verified = "Não foi possível verificar o resultado. Atualize a lista."; }
            Review("Verificação após a remoção", verified + "\r\n\r\n" + log +
                "\r\n\r\nEtapas manuais pendentes\r\n" + string.Join("\r\n", selected.Where(x => x.Guide != null).Select(x => x.Name)));
        });
    }
}
