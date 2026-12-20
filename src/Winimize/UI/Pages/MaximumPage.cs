using System.Diagnostics;
namespace Winimize;

internal sealed partial class MainForm
{
    const string MaximumRisk = "Máximo inclui 47 políticas, 19 ajustes de jogos e 21 serviços. Pode atrasar correções de segurança, limitar relatórios de erros, afetar controles parentais e reduzir o isolamento dos serviços. Só altera o tipo de início, sem parar serviços em uso.";
    const string MaximumUndo = "Os ajustes adicionais do Máximo registrados para esta conta serão restaurados. Escolhas manuais anteriores serão preservadas.";

    // A separate elevated process rebuilds the fixed catalog and asks for approval.
    // No registry addresses or commands are accepted from the caller.
    internal int ReviewMachine(bool enable,Guid owner,string signature)
    {
        var pc = Maximum.Scope(true,enable,owner,out _);
        if (owner==Guid.Empty || pc.Changes.Count==0 || Maximum.Signature(pc)!=signature) return 3;
        using var dialog = BuildDialog("Máximo · todas as contas",
            (enable ? MaximumRisk : MaximumUndo) + "\r\n\r\nConfira as mudanças do computador. Cancelar mantém os ajustes da conta intactos.\r\n\r\n" +
            Maximum.Details(pc.Filter(s=>pc.Changes.Any(c=>c.Item==s))),enable?"Aplicar no PC":"Restaurar");
        dialog.StartPosition = FormStartPosition.CenterScreen;
        if (dialog.ShowDialog()!=DialogResult.OK) return 2;
        var fresh = Maximum.Scope(true,enable,owner,out var writer);
        if (writer==null || Maximum.Signature(fresh)!=signature) return 3;
        var log = writer.Apply(fresh,maximumId:owner);
        if (!log.Any(x=>x.StartsWith("Falha"))) return 0;
        MessageBox.Show(string.Join("\r\n",log.Where(x=>x.StartsWith("Falha"))),"Máximo · falhas no computador",
            MessageBoxButtons.OK,MessageBoxIcon.Warning);
        return 4;
    }

    async Task<int> ApplyComputer(Preview pc,bool enable)
    {
        var args = $"--maximo {(enable ? "aplicar" : "restaurar")} {history.MaximumId:N} {Maximum.Signature(pc)}";
        try
        {
            using var helper = Process.Start(new ProcessStartInfo(Environment.ProcessPath!,args)
                { UseShellExecute = true, Verb = "runas" });
            if (helper == null) return 2;
            await helper.WaitForExitAsync();
            return helper.ExitCode;
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode==1223) { return 2; }
    }

    async Task<List<string>?> ApplyReviewed(Preview reviewed,bool restore)
    {
        var log = new List<string>();
        bool enable = mode==2 && !restore;
        var pc = reviewed.Filter(Maximum.Machine);
        var account = reviewed.Filter(Maximum.Account);
        var standard = reviewed.Filter(Maximum.Standard);
        if (enable && history.MaximumId==Guid.Empty && (pc.Changes.Count>0 || account.Changes.Count>0))
        {
            history.MaximumId = Guid.NewGuid();
            Backups.Save(history);
        }
        if (pc.Changes.Count>0)
        {
            status.Text = "Aguardando administrador…";
            int result = await ApplyComputer(pc,enable);
            if (result is 2 or 3 or 5)
            {
                Warn(result switch
                {
                    2 => "A revisão administrativa foi cancelada. Nenhum ajuste aplicado.",
                    5 => "Feche a outra janela de políticas do Winimize e tente novamente.",
                    _ => "A prévia do computador mudou. Revise a lista atualizada antes de aplicar."
                });
                return null;
            }
            var after = Maximum.Scope(true,enable,history.MaximumId,out _);
            foreach (var c in pc.Changes)
            {
                var d = after.Decisions.GetValueOrDefault(c.Item.Id);
                bool confirmed = c.Restore ? d == null : d?.Kind == ActionKind.Already;
                log.Add((confirmed ? "OK · PC · " : "Falha · PC · ") + c.Item.Title +
                    (confirmed ? "" : " · " + (d?.Reason ?? "gravação não confirmada")));
            }
            if (result!=0) log.Add("Falha · o administrador não confirmou todas as alterações do computador.");
        }
        if (account.Changes.Count>0)
        {
            var fresh = Maximum.Scope(false,enable,history.MaximumId,out var writer);
            if (writer==null || !SamePlan(account,fresh))
                log.Add("Falha · os ajustes da conta mudaram após a revisão. Confira a lista atualizada.");
            else log.AddRange(writer.Apply(fresh,maximumId:history.MaximumId));
        }
        // Machine policies can supersede per-user preferences. Write only reviewed changes
        // that are still available, using live policy reads after the elevated window closes.
        var actual = planner.Plan(settings,CurrentChoice(restore).Selected.ToHashSet(),restore);
        if (SamePlan(standard,actual)) log.AddRange(planner.Apply(actual));
        else log.Add("Falha · as preferências do Windows mudaram após a revisão. Revise antes de reaplicar.");
        return log;
    }
}
