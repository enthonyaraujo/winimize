using System.Diagnostics;
using System.Text;

namespace Winimize;

internal enum OriginalScript { Menu, Policies }

internal static class OriginalScripts
{
    internal static string[] Sources(OriginalScript mode) => mode switch
    {
        OriginalScript.Menu => ["Otimizador_Gamer.bat"],
        OriginalScript.Policies => ["executar_otimizar_gpedit.bat","otimizar_gpedit.ps1"],
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    internal static string Warning(OriginalScript mode) =>
        (mode == OriginalScript.Menu
            ? "O menu do BAT abre em outra janela. As opções 1 e 2 podem excluir a pasta de jogos da Steam da verificação do Defender, parar serviços, alterar a rede e reduzir o isolamento de processos. A limpeza pode apagar arquivos temporários de forma permanente. A opção 5 remove políticas e usa padrões genéricos."
            : "O lançador executa o PowerShell original imediatamente e aplica as 44 entradas, inclusive as de compatibilidade, relatórios de falha e atualizações.") +
        "\r\n\r\nA execução integral ignora as marcações e as verificações da tabela. Pode substituir políticas existentes, restringir atualizações e afetar todas as contas. Os ajustes de usuário afetam a conta elevada." +
        "\r\n\r\nO script não cria o histórico do Winimize. Restaurar itens não desfaz essa execução. Faça um backup antes de continuar.";

    internal static ProcessStartInfo StartInfo(OriginalScript mode, string directory)
    {
        string system = Environment.SystemDirectory;
        var start = new ProcessStartInfo(Path.Combine(system,"cmd.exe"),"/d /c " + Sources(mode)[0])
        {
            UseShellExecute = false, WorkingDirectory = directory, CreateNoWindow = false
        };
        start.Environment["PATH"] = string.Join(";",system,Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Path.Combine(system,"WindowsPowerShell","v1.0"),Path.Combine(system,"wbem"));
        start.Environment["TEMP"] = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Temp");
        start.Environment["ProgramFiles(x86)"] = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        return start;
    }

    // The elevated process only runs bundled, fixed names, never a path supplied by a caller.
    internal static Task<int> Run(OriginalScript mode) => Run(mode, false);
    internal static Task<int> RunMaximum() => Run(OriginalScript.Menu, true);
    static async Task<int> Run(OriginalScript mode, bool maximum)
    {
        if (!Local.Admin) throw new UnauthorizedAccessException();
        if (LegacyValues.Managed()) throw new InvalidOperationException("Gerenciamento externo ou indeterminado. Execução cancelada.");
        string root = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!Path.IsPathFullyQualified(root)) throw new IOException("Pasta de programas indisponível.");
        string directory = Path.Combine(root,"Winimize-"+Guid.NewGuid().ToString("N"));
        var start = StartInfo(mode,directory);
        if (maximum)
        {
            start.CreateNoWindow = true;
            start.RedirectStandardInput = true;
        }
        var files = Sources(mode);
        Directory.CreateDirectory(directory);
        try
        {
            foreach (string file in files)
            {
                using var stream = new FileStream(Path.Combine(directory,file),FileMode.CreateNew,FileAccess.Write,FileShare.None);
                string source = maximum ? MaximumLegacy.Commands() : LegacyCatalog.Read(file);
                stream.Write(Encoding.UTF8.GetBytes(source.ReplaceLineEndings("\r\n")));
            }
            using var process = Process.Start(start) ?? throw new IOException("Não foi possível abrir o script.");
            if (maximum) process.StandardInput.Close();
            await process.WaitForExitAsync();
            return process.ExitCode;
        }
        finally
        {
            foreach (string file in files) File.Delete(Path.Combine(directory,file));
            Directory.Delete(directory,false);
        }
    }
}
