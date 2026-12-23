namespace Winimize;

internal static class MaximumLegacy
{
    internal const string Warning =
        "Integral executa a opção 1 do BAT após os ajustes do Winimize. Pode sobrescrever políticas locais, restringir atualizações e tentar parar e desativar os 27 serviços, inclusive os marcados como protegidos. Pode impedir atualizações do Edge e afetar busca, modo avião e localização. O Windows pode recusar.\r\n\r\n" +
        "Tenta excluir a pasta steamapps da verificação do Defender, reduzindo a proteção dos arquivos nessa pasta. Apaga temporários do usuário e do Windows permanentemente. Feche os demais programas.\r\n\r\n" +
        "Também aplica o plano de energia do BAT, ajustes TCP em todos os adaptadores, gpupdate /force, desativação da hibernação e limpeza do DNS. Os 44 valores do PowerShell já estão no BAT.\r\n\r\n" +
        "Restaurar só recupera os ajustes registrados pelo Winimize. As operações adicionais do BAT não têm cópia automática. Cada execução integral repete a limpeza.";

    internal static readonly string[] Actions = [
        "Parar e desativar os 27 serviços", "Ativar plano de alto desempenho",
        "Ajustar TCP em todos os adaptadores", "Excluir steamapps da análise do Defender, se existir",
        "Reaplicar os valores do BAT, inclusive políticas divergentes", "Atualizar diretivas com gpupdate /force",
        "Desligar hibernação e inicialização rápida", "Apagar temporários da conta e do Windows", "Limpar cache DNS"
    ];

    // Only the embedded option 1. No menu, self-elevation, pause or factory reset.
    // Handle the two recursive deletions in managed code and flush DNS afterwards.
    internal static string Commands()
    {
        string bat = LegacyCatalog.Read("Otimizador_Gamer.bat").ReplaceLineEndings("\n");
        int start = bat.IndexOf("\n:SUB_JOGOS\n", StringComparison.Ordinal);
        int end = bat.IndexOf("\ndel /f /s /q ", StringComparison.Ordinal);
        if (start < 0 || end <= start || !bat.Contains("call :SUB_JOGOS\ncall :SUB_GPEDIT\ncall :SUB_LIMPEZA\n"))
            throw new InvalidDataException("A sequência do BAT mudou. Revise a opção 1.");
        var commands = new System.Text.StringBuilder(
            "@echo off\nchcp 65001 >nul\nsetlocal EnableDelayedExpansion\nset /a failed=64 >nul\n" +
            "call :SUB_JOGOS\ncall :SUB_GPEDIT\ncall :SUB_LIMPEZA\nexit /b !failed!\n");
        foreach (string line in bat[start..end].Split('\n'))
        {
            commands.AppendLine(line);
            // The original suppresses output and reports success unconditionally.
            if (line.StartsWith("gpupdate /force")) commands.AppendLine("if errorlevel 1 set /a failed+=2 >nul");
            if (line.StartsWith("powercfg -h off")) commands.AppendLine("if errorlevel 1 set /a failed+=4 >nul");
            if (line.TrimStart().StartsWith("powershell "))
                commands.AppendLine(line.Contains("steamapps") ? "if errorlevel 1 set /a failed+=16 >nul" :
                    "if errorlevel 1 set /a failed+=8 >nul");
            if (line.StartsWith("echo   [+] Plano")) commands.AppendLine("if errorlevel 1 set /a failed+=1 >nul");
        }
        return commands.AppendLine("exit /b").ToString();
    }

    static string CleanTemporaryFiles()
    {
        int deleted = 0, skipped = 0;
        foreach (var folder in new[]{Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.Windows})
        {
            string parent = Environment.GetFolderPath(folder);
            if (!Path.IsPathFullyQualified(parent)) { skipped++; continue; }
            var root = new DirectoryInfo(Path.Combine(parent,"Temp"));
            if (!root.Exists) continue;
            try
            {
                for (var p = root; p != null; p = p.Parent)
                    if (p.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException();
                var options = new EnumerationOptions { RecurseSubdirectories = true,
                    AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = true };
                foreach (var file in root.EnumerateFiles("*",options))
                {
                    try
                    {
                        if (file.IsReadOnly) file.IsReadOnly = false;
                        file.Delete();
                        deleted++;
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { skipped++; }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { skipped++; }
        }
        return (skipped>0 ? "Falha parcial · " : "") + $"Temporários · {deleted} arquivos apagados · {skipped} falhas. Links e pastas inacessíveis são ignorados.";
    }

    internal static List<string> Verify(Func<LegacyItem,Value?> read, Func<Setting,uint> state)
    {
        var differences = new List<string>();
        foreach (var row in LegacyCatalog.Items)
        {
            var s = row.Setting;
            try
            {
                var value = read(row);
                if (value != s.Target)
                    differences.Add($"Falha · {(row.Machine ? "PC" : "Conta")} · {s.Title} ({s.Name}) · esperado {s.Target.Data}, encontrado {value?.Data ?? "ausente"}.");
                else if (row.Module=="Serviços" && state(s)!=1)
                    differences.Add($"Falha · {s.Name} · início desativado, parada ainda não confirmada.");
            }
            catch (Exception e) { differences.Add($"Falha · {s.Name} · {e.Message}"); }
        }
        int total = LegacyCatalog.Items.Length;
        differences.Insert(0,$"BAT · {total-differences.Count}/{total} destinos conferidos. O BAT pode omitir erros de rede e da exclusão da Steam.");
        return differences;
    }

    internal static async Task<List<string>> Apply()
    {
        var log = new List<string>();
        using var gate = new Mutex(true, @"Global\Winimize.Politicas", out bool first);
        if (!first) return ["Falha · feche a outra janela de políticas para executar o BAT."];
        try
        {
            int code = await OriginalScripts.RunMaximum();
            if (code is < 64 or > 95) throw new IOException($"BAT interrompido (código {code}). Confira as alterações.");
            if ((code & 1)!=0) log.Add("Falha · plano de energia.");
            if ((code & 2)!=0) log.Add("Falha · atualização de diretivas.");
            if ((code & 4)!=0) log.Add("Falha · desativação da hibernação.");
            if ((code & 8)!=0) log.Add("Falha · ajustes TCP do BAT.");
            if ((code & 16)!=0) log.Add("Falha · exclusão da Steam no Defender.");
            if (code==64) log.Add("Energia, rede, diretivas e hibernação · comandos encerrados sem erro informado.");
            log.Add(await Task.Run(CleanTemporaryFiles));
            log.Add(await LegacyTools.Run(Maintenance.Dns));
        }
        catch (Exception e) { log.Add("Falha · opção 1 do BAT · " + e.Message); }
        finally { gate.ReleaseMutex(); }
        var pc = new LegacyValues(true);
        var user = new LegacyValues(false);
        log.InsertRange(0,Verify(row=>(row.Machine ? pc : user).Get(row.Setting),LegacyServices.ServiceState));
        return log;
    }
}
