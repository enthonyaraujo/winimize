using System.Diagnostics;
namespace Winimize;

internal sealed partial class MainForm
{
    const string Legacy = """
        Opções originais · apenas para consulta
        1. Otimização completa · reúne jogos, políticas e limpeza.
        2. Jogos · serviços, energia, HAGS, Modo de Jogo, rede, captura e teclado.
        3. GPEDIT e privacidade · telemetria, compatibilidade, pesquisa, Edge, Widgets, Copilot, sincronização e atualizações.
        4. Limpeza · temporários, hibernação e cache DNS.
        5. Restauração · o BAT define padrões genéricos. O aplicativo só desfaz o que registrou.
        0. Sair.

        O aplicativo não executa os arquivos originais. Abrir o BAT diretamente mantém os riscos anteriores.
        • Exclusão da Steam no Defender pode deixar arquivos sem verificação.
        • Agrupar processos de serviços reduz o isolamento.
        • Restringir atualizações pode impedir correções.
        • Desativar serviços em lote pode afetar diagnósticos e dispositivos.

        Nenhum serviço ou tarefa foi aprovado para alteração automática. São preservados nos três tipos de otimização até haver evidência de ganho e reversão segura.

        """;
    static async Task<string> Processes()
    {
        var start = new Dictionary<int, TimeSpan>();
        foreach (var p in Process.GetProcesses())
            using (p) try { start[p.Id] = p.TotalProcessorTime; } catch { }
        var t = Stopwatch.StartNew(); await Task.Delay(2200);
        List<(double cpu, long ram, string name)> rows = [];
        foreach (var p in Process.GetProcesses())
            using (p) try
                {
                    if (!start.TryGetValue(p.Id, out var prior) || p.Id == 0) continue;
                    var load = Math.Max(0, (p.TotalProcessorTime - prior).TotalSeconds / t.Elapsed.TotalSeconds * 100 / Environment.ProcessorCount);
                    rows.Add((load, p.WorkingSet64, p.ProcessName + "  ·  " + p.Id + (p.MainWindowHandle == 0 ? "  ·  sem janela" : "")));
                }
                catch { }
        return "CPU média e RAM residente por processo. Feche a janela do aplicativo e repita para comparar. Sem janela não confirma uso da bandeja. Para sair, use Sair no menu do próprio aplicativo.\r\n\r\n" +
            string.Join("\r\n", rows.OrderByDescending(x => x.cpu).ThenByDescending(x => x.ram).Select(x => $"{x.cpu:0.0}%   {x.ram / 1048576d:0} MB   {x.name}"));
    }
    void DiagnosticPage()
    {
        Txt("Diagnóstico e recursos", 26, 119, 705, 46, 16, Ink, true);
        int y = 176;
        void Row(string symbol, string title, string hint, string action, Action click)
        {
            OptionRow(y, symbol, title, hint, action, click, 63); y += 69;
        }
        Row(Symbols.Chart, "Bandeja e processos", "Compare o uso de CPU e RAM com o aplicativo aberto e depois de fechar a janela.", "Medir processos", () => _ = Run("Medindo por dois segundos…", async () => Review("Processos em execução", await Processes())));
        Row(Symbols.Power, "Modo de eficiência", "Use apenas em apps opcionais com CPU alta em segundo plano. Evite serviços.", "Gerenciador de Tarefas", () => Open(Path.Combine(Environment.SystemDirectory, "Taskmgr.exe")));
        Row(Symbols.Globe, "Abas inativas", "Revise as exceções antes de suspender páginas que precisam continuar ativas.", "Ver instruções", () => Review("Economia de memória", "Cole o endereço na barra do navegador correspondente.\r\n\r\nEdge   ·   edge://settings/system\r\nRevise Guias em suspensão.\r\n\r\nChrome   ·   chrome://settings/performance\r\nRevise Economia de memória.\r\n\r\nPreserve exceções para chamadas, mensagens e sites importantes. Compare as mesmas abas antes e depois."));
        Row(Symbols.Monitor, "WSL 2 e Microsoft Defender", "Verifique a recuperação de cache e a disponibilidade do analisador da Microsoft.", "Consultar estado", () => _ = Run("Consultando recursos locais…", async () => Review("Estado local", await Scripts.Run("Health"))));
        Row(Symbols.Shield, "Analisador do Defender", "Se a CPU subir durante verificações, investigue o custo de arquivos e processos.", "Guia da Microsoft ↗", () => Open("https://learn.microsoft.com/pt-br/defender-endpoint/performance-analyzer-reference"));
        Row(Symbols.List, "Scripts originais, serviços e tarefas", "Veja os 21 serviços, as tarefas visíveis e os ajustes bloqueados por segurança.", "Consultar inventário", () => _ = Run("Consultando serviços e tarefas…", async () => Review("Auditoria de compatibilidade", Legacy + await Scripts.Run("Audit"))));
    }
}
