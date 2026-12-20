using System.Diagnostics;
namespace Winimize;

internal sealed partial class MainForm
{
    void OpenMachine() => _ = Run("Aguardando a janela de administrador…", async () =>
    {
        try
        {
            var previous = Maximum.Scope(true,false,history.MaximumId,out _);
            using var elevated = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, legacyTools ? "--manutencao" : "--politicas")
                { UseShellExecute = true, Verb = "runas" });
            if (elevated == null) return;
            await elevated.WaitForExitAsync();
            if (previous.Changes.Any(c=>Delivery.Relevant(c.Item) && c.From!=c.To))
            {
                var current = Maximum.Scope(true,false,history.MaximumId,out _);
                var verification = Delivery.IndividualRestore(previous,current,new LegacyValues(true));
                if (verification!=null)
                {
                    history.Incomplete = true;
                    Backups.Save(history);
                    if (Reports.Waiting==null || Review("Verificar restauração do DoSvc",
                        "O ajuste foi restaurado. Agendar a verificação após reiniciar substitui o relatório pendente. Voltar mantém o relatório anterior.", "Agendar"))
                    {
                        Reports.Schedule(null,"Restauração individual do DoSvc.",delivery:verification);
                        Review("Verificação agendada","Reinicie quando puder e entre na mesma conta para conferir a restauração.");
                    }
                }
            }
        }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { }
    });
    void ToolsPage()
    {
        Txt("Energia e limpeza",26,119,355,45,16,Ink,true);
        Btn("Scripts e políticas",508,124,183,() => { legacyTools = false; Render(); });
        Btn(adminView ? "Fechar" : "PC como admin",702,124,220,() => { if (adminView) Close(); else OpenMachine(); });
        Txt("Selecione uma ação e confira o impacto. Cada alteração requer confirmação separada.",26,171,896,32,10,Soft);
        var list = Grid(false,210,325,("Recurso",250),("Ação",158),("Impacto",467));
        list.AccessibleName = "Ferramentas dos scripts";
        var detail = Txt("",26,541,896,56,10,Soft);
        Btn("Voltar",538,617,140,() => { legacyTools = false; Render(); });
        var button = Btn("Selecionar recurso",690,617,232,Perform,true);
        void Row(string title,string verb,string effect,Action? action)
        {
            var row = new ListViewItem([title,verb,effect]) { Tag = action, ToolTipText = effect, UseItemStyleForSubItems = false };
            row.SubItems[1].ForeColor = action == null ? Soft : Blue;
            list.Items.Add(row);
        }
        void Command(string title, Maintenance command, string effect)
        {
            Row(title,adminView ? "Revisar" : "Abrir como admin",effect,() =>
            {
                if (!adminView) { OpenMachine(); return; }
                string? scheme = null;
                string description = effect;
                if (command == Maintenance.HighPower)
                {
                    scheme = LegacyTools.InstalledPlan();
                    if (scheme == null) { Warn("Nenhum dos três planos do BAT está disponível. Confira Opções de energia."); return; }
                    description += "\r\nPlano selecionado · " + scheme;
                }
                if (!Review(title,description + "\r\n\r\nA operação afeta o computador inteiro.", "Confirmar")) return;
                _ = Run("Executando " + title + "…",async () => Review(title,await LegacyTools.Run(command,scheme)));
            });
        }
        if (!adminView)
        {
            Row("Arquivos temporários","Abrir limpeza","Revise arquivos do usuário e do sistema no utilitário do Windows. Exclusões são permanentes.",
                () => Open(Path.Combine(Environment.SystemDirectory,"cleanmgr.exe")));
            Row("Gráficos · HAGS","Abrir gráficos","Verifique se a GPU oferece agendamento acelerado por hardware.",() => Open("ms-settings:display-advancedgraphics"));
            Row("Teclas de acessibilidade","Acessibilidade","Revise aderência, filtro e alternância individualmente.",() => Open("ms-settings:easeofaccess-keyboard"));
            Row("Localização","Privacidade","Revise permissões e o recurso Localizar meu dispositivo.",() => Open("ms-settings:privacy-location"));
            Row("Serviços do BAT","Consultar serviços",string.Join(", ",LegacyCatalog.Services),() =>
                _ = ReadOnlyJob("Consultando serviços…",async token => Review("Serviços e tarefas",await Scripts.Run("Audit",RecentPeaks(),token:token))));
            Row("Planos de energia","Opções de energia","Escolha um plano específico do fabricante nas opções do Windows.",
                () => Open(Path.Combine(Environment.SystemDirectory,"powercfg.cpl")));
        }
        Command("Alto desempenho",Maintenance.HighPower,"Ativa o primeiro dos três planos disponíveis na ordem do BAT. Pode aumentar consumo, calor e ruído.");
        Command("Restaurar plano anterior",Maintenance.RestorePower,"Recupera o plano de energia salvo pelo Winimize.");
        Command("Desligar hibernação",Maintenance.HibernateOff,"Remove o arquivo de hibernação e desativa também a inicialização rápida. Evite em notebooks.");
        Command("Restaurar hibernação",Maintenance.RestoreHibernate,"Religa a hibernação se o Winimize registrou a mudança.");
        Command("Limpar cache DNS",Maintenance.Dns,"Descarta o cache de nomes. As próximas consultas podem demorar mais. Sem desfazer.");
        Command("Atualizar diretivas",Maintenance.RefreshPolicy,"Executa gpupdate /force. Reprocessa também outras políticas e pode substituir preferências. Sem desfazer.");
        Row("Rede · Nagle","Menu do BAT","Parte das opções 1 e 2. Afeta todos os adaptadores junto com os demais ajustes de jogos.",LegacyFiles);
        Row("Defender · Steam","Menu do BAT","As opções 1 e 2 podem excluir a pasta da Steam da verificação do antivírus. A opção 5 pode remover a exclusão.",LegacyFiles);
        status.Text = "Ações avançadas · confira o impacto";
        status.ForeColor = Alert;
        void SelectRow()
        {
            var row = list.SelectedItems.Count > 0 ? list.SelectedItems[0] : null;
            button.Enabled = row?.Tag is Action;
            button.Text = row?.SubItems[1].Text ?? "Selecionar recurso";
            detail.Text = row?.ToolTipText ?? "Escolha um recurso para ver os detalhes.";
        }
        void Perform()
        {
            if (list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is Action action) action();
        }
        list.SelectedIndexChanged += (_,_) => SelectRow();
        SelectRow();
    }
}
