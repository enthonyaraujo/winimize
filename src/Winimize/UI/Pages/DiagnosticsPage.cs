using System.Diagnostics;
namespace Winimize;

internal sealed partial class MainForm
{
    const string Legacy = """
        Acesse Otimização → Scripts originais e políticas para revisar e aplicar os ajustes disponíveis.
        1. Otimização completa · reúne jogos, políticas e limpeza.
        2. Jogos · serviços, energia, HAGS, Modo de Jogo, rede, captura e teclado.
        3. GPEDIT e privacidade · telemetria, compatibilidade, pesquisa, Edge, Widgets, Copilot, sincronização e atualizações.
        4. Limpeza · temporários, hibernação e cache DNS.
        5. Restauração · o BAT define padrões genéricos. O aplicativo só desfaz o que registrou.
        0. Sair.

        Executar scripts abre os originais após confirmação. A execução integral tem riscos e não cria backup.
        • Exclusão da Steam no Defender pode deixar arquivos sem verificação.
        • Agrupar processos de serviços reduz o isolamento.
        • Restringir atualizações pode impedir correções.
        • Desativar serviços em lote pode afetar diagnósticos e dispositivos.

        Máximo inclui os 27 serviços e altera apenas o tipo de início. Scripts originais permite a revisão individual.

        """;
    DateTime[] cpuPeaks = [];
    string RecentPeaks() => string.Join(",", cpuPeaks.Where(t => t >= DateTime.UtcNow.AddMinutes(-10))
        .Select(t => t.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    void Analyze(bool extended) => _ = ReadOnlyJob(extended ? "Medindo 30 intervalos…" : "Medindo processos…", async token =>
    {
        DateTime[] peaks = [];
        var label = status;
        if (extended) loading.SetProgress(0);
        var progress = extended ? new Progress<int>(n =>
        {
            if (!label.IsDisposed && !token.IsCancellationRequested)
            {
                label.Text = $"Medindo processos · {n} de 30 amostras";
                loading.SetProgress(n/30f);
            }
        }) : null;
        var summary = await Task.Run(() => ProcessSurvey.Measure(extended, token, times => peaks = times, progress), token);
        token.ThrowIfCancellationRequested();
        if (extended) cpuPeaks = peaks;
        survey = summary;
        showSurvey = true;
        sortBy = 2;
        descending = true;
    });
    void DiagnosticPage()
    {
        if (showSurvey && survey != null) { SurveyPage(survey); return; }
        if (survey != null) Btn("Última análise", 456, 617, 180, () => { showSurvey = true; Render(); }, symbol: Symbols.Chart);
        Txt("Diagnóstico e recursos", 26, 119, 355, 46, 16, Ink, true);
        Btn("Revisar indexação", 404, 124, 172, () =>
        {
            if (Review("Pesquisa do Windows", "Revise locais indexados apenas se a busca consome recursos repetidamente. Registre sua escolha anterior. Excluir pastas da pesquisa reduz a cobertura. Preserve as proteções de segurança.", "Configurações")) Open("ms-settings:search-windows");
        });
        Btn("OneDrive ↗", 586, 124, 128, () => Open("https://support.microsoft.com/en-us/onedrive/choose-which-onedrive-folders-you-want-to-sync-on-windows-or-macos"));
        Btn("Analisar por 30 s", 724, 124, 198, () => Analyze(true), true, symbol: Symbols.Chart);
        status.Width = S(500);
        Btn("Gravação avançada · WPR ↗", 646, 617, 276, () => Open("https://learn.microsoft.com/en-us/windows-hardware/test/wpt/introduction-to-wpr"));
        int y = 176;
        void Row(string symbol, string title, string hint, string action, Action click)
        {
            OptionRow(y, symbol, title, hint, action, click, 63); y += 69;
        }
        Row(Symbols.Chart, "Bandeja e processos", "Compare o uso de CPU e RAM com o aplicativo aberto e depois de fechar a janela.", "Medir processos", () => Analyze(false));
        Row(Symbols.Power, "Modo de eficiência", "Use apenas em apps opcionais com CPU alta em segundo plano. Evite serviços.", "Gerenciador de Tarefas", () => Open(Path.Combine(Environment.SystemDirectory, "Taskmgr.exe")));
        Row(Symbols.Globe, "Abas inativas", "Revise as exceções antes de suspender páginas que precisam continuar ativas.", "Ver instruções", () => Review("Economia de memória", "Cole o endereço na barra do navegador correspondente.\r\n\r\nEdge   ·   edge://settings/system\r\nRevise Guias em suspensão.\r\n\r\nChrome   ·   chrome://settings/performance\r\nRevise Economia de memória.\r\n\r\nPreserve exceções para chamadas, mensagens e sites importantes. Compare as mesmas abas antes e depois."));
        Row(Symbols.Monitor, "WSL 2 e Microsoft Defender", "Verifique a recuperação de cache e a disponibilidade do analisador da Microsoft.", "Consultar estado", () => _ = Run("Consultando recursos locais…", async () => Review("Estado local", await Scripts.Run("Health"))));
        Row(Symbols.Shield, "Analisador do Defender", "Se a CPU subir durante verificações, investigue o custo de arquivos e processos.", "Guia da Microsoft ↗", () => Open("https://learn.microsoft.com/pt-br/defender-endpoint/performance-analyzer-reference"));
        Row(Symbols.List, "Scripts originais, serviços e tarefas", "Consulte os 27 serviços, as tarefas visíveis e os riscos dos scripts originais.", "Consultar inventário", () => _ = ReadOnlyJob("Consultando serviços e tarefas…", async token => Review("Auditoria de compatibilidade", Legacy + await Scripts.Run("Audit", RecentPeaks(), token: token))));
    }
}
