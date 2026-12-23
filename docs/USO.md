# Guia do Winimize

## Primeiros passos

O painel exige permissão de administrador. Ao abrir o executável, o próprio Winimize solicita a elevação pelo Windows, sem configurar a aba Compatibilidade. Se cancelar, o painel permanece fechado. Se você informar as credenciais de outra conta, o painel usará o perfil, as preferências e o histórico dessa conta. A coleta automática de relatório após o logon continua sem pedir elevação.

1. Abra **Winimize.exe** normalmente. A tela **Início** mostra os dados do computador. Use o botão no topo do menu para recolher ou expandir os rótulos. Em **Aparência**, escolha **Windows** para acompanhar o modo claro ou escuro dos aplicativos do sistema. Para manter um tema fixo, escolha **Grafite** (padrão), **Preto** ou **Claro**. O aplicativo lembra o tema.
2. Abra **Otimização** pelo menu ou pelo cartão em **Início**. Escolha **Conservador**, **Personalizado** ou **Máximo**. A lista mostra o que vai mudar, o que será mantido e o que já está configurado. No tipo Personalizado, marque o que quer desativar ou limitar. **Ver detalhes** explica os efeitos. Trocar a seleção na tela não grava nada.
3. Feche os demais programas e clique uma vez em **Aplicar otimização**. Se houver mudanças, a medição procura dez amostras estáveis por até vinte segundos, seguida da consulta local de serviços e proteções. Os ajustes ficam salvos para a conta atual ao fechar o executável e após reiniciar. Alguns só entram em vigor no próximo logon. Se tudo já estiver configurado, o aplicativo salva apenas a escolha e preserva qualquer medição pendente. Reinicie quando for conveniente e entre na mesma conta para concluir uma comparação agendada.
4. Em **Relatório**, verifique o resultado ou cancele uma coleta pendente. O agendador tenta iniciar uma cópia temporária sem elevação, com gatilho de logon válido por sete dias. Ao concluir, o aplicativo tenta remover a tarefa e a cópia. Se a tarefa expirar, houver bloqueios ou a coleta falhar, verifique a pendência nessa seção. Uma restrição do Agendador pode impedir a comparação automática.

### Scripts originais e políticas

Entre em **Otimização → Scripts originais e políticas**. O catálogo confere os 66 destinos de Registro do BAT, identifica os 44 compartilhados com o PowerShell e lê a lista de 27 serviços. Os botões GPEDIT, Jogos e Serviços levam à primeira linha de cada grupo sem marcar itens.

1. Confira o alcance, valor atual e efeito. **Ausente** indica falta do valor ou serviço consultado. **Já configurado** indica que o valor coincide com o alvo. **Aplicado** indica uma alteração registrada pelo Winimize. Use **Detalhes** para conferir o endereço, o valor original do script e eventuais restrições.
2. Marque as opções da conta ou use **Marcar todos** para selecionar os itens disponíveis nos três grupos do escopo aberto. Para mudar o PC, abra **PC como admin** e escolha os itens nessa janela. Domínio ou gestão MDM detectada, falhas nessa consulta e políticas divergentes restringem a edição. Confira em especial os itens em âmbar, que podem afetar a segurança, as atualizações e a estabilidade.
3. Clique em **Revisar seleção** e confira os valores antes de confirmar. Para desfazer uma escolha manual, abra **Restaurar itens** no mesmo escopo. Só os itens marcados mudam. O histórico é separado em `HKCU\SOFTWARE\Winimize\Legacy` e `HKLM\SOFTWARE\Winimize\Legacy`. Scripts executados anteriormente por fora não deixaram essa cópia. Não há como reconstruir com certeza o estado anterior dessas execuções.

| Módulo | Como funciona |
| --- | --- |
| GPEDIT | Grava e confere valores no Registro como os originais. A edição do Windows pode ignorar uma chave. A gravação não edita arquivos Registry.pol nem comprova o efeito em gpedit.msc. Atualizar diretivas é uma operação separada que também pode reaplicar outras políticas. |
| Jogos | Os 19 ajustes incluem HAGS, acessibilidade, rede, prioridades e agrupamento de serviços. Os parâmetros dependem da versão do Windows e do hardware. Não há garantia de ganho de desempenho. |
| Serviços | A tabela permite revisar os 27 serviços e alterar o tipo de início. Não encerra serviços ativos. Dependentes, início especial, ausência ou falta de acesso podem impedir a mudança. A restauração recupera o tipo de início salvo. |
| Energia e limpeza | Revise temporários no utilitário do Windows. No modo administrativo, há controles separados para plano de energia, hibernação, DNS e atualização de diretivas. Plano e hibernação têm restauração própria. A limpeza, o descarte do cache DNS e o reprocessamento de diretivas não têm desfazer. |

#### Execução integral dos arquivos

**Executar scripts** abre o conteúdo dos quatro arquivos. Escolha o BAT, o PowerShell ou seu lançador e revise a execução na janela administrativa. O README é somente leitura. A abertura da janela ou a elevação não aplica ajustes.

- **Otimizador_Gamer.bat** abre o menu original, com otimização completa, jogos, GPEDIT, limpeza e restauração. Jogos e otimização completa podem adicionar uma exclusão da Steam no Defender, alterar TCP em todas as interfaces, interromper serviços e reduzir o isolamento. A limpeza pode apagar arquivos permanentemente. A restauração do BAT pode excluir chaves inteiras e alterar a exclusão do Defender.
- **otimizar_gpedit.ps1** e **executar_otimizar_gpedit.bat** usam o lançador original. Após a confirmação, as 44 diretivas são processadas de uma vez e o script pede a atualização das políticas. Isso pode restringir atualizações e relatórios de falhas.

**A execução integral ignora a seleção da tabela e não cria cópia para Restaurar itens.** Faça backup antes de prosseguir. A conta elevada recebe as mudanças de usuário. Após o encerramento, confira o estado na tabela. Um código de saída zero não garante que cada comando funcionou.

### Indicadores do painel

A cada três segundos, o painel atualiza CPU, GPU, RAM, processos, tempo ligado e tráfego de rede. O monitoramento pausa ao minimizar ou mudar de seção. A GPU indica o mecanismo mais ocupado entre as placas. A rede soma envio e recebimento dos adaptadores ativos. Um traço indica que a leitura ainda não está disponível.

Depois de exibir a janela, o aplicativo consulta o hardware, a capacidade e o espaço livre da unidade do Windows, as entradas distintas do menu Iniciar e os serviços em execução. A contagem de **Aplicativos** pode ser diferente do número de itens disponíveis para remoção. Clique nos cartões para abrir os detalhes ou a seção correspondente. Em **Hardware → Atualizar**, renove os dados estáticos. Sair da seção suspende a consulta do painel.

### Tipos de otimização e restauração

| Tipo | Efeito |
| --- | --- |
| Conservador | Solicita ao Edge que dispense o pré-carregamento. A abertura inicial pode demorar mais. |
| Personalizado | Permite selecionar os ajustes individualmente, incluindo efeitos visuais e permissões de segundo plano conhecidas. |
| Máximo | Mantém os ajustes de Edge, Widgets, aparência e segundo plano e inclui as 47 políticas, 19 configurações de jogos e 27 serviços do catálogo. Widgets já faz parte dos ajustes da conta e aparece uma única vez. |

**Antes de aplicar o Máximo**, confira **Ver detalhes**. O tipo pode atrasar correções do Windows e da Store, reduzir o isolamento de serviços, interromper recursos de acessibilidade e afetar o controle parental. A lista distingue mudanças na conta e no PC, valores existentes e restrições.

Em **Aplicar Máximo**, escolha **Integral** para incluir a opção 1 do BAT. **Só ajustes** mantém o comportamento anterior. A etapa de ajustes do Winimize altera o tipo de início dos serviços sem encerrar processos e registra o que puder restaurar.

Os seis serviços adicionais são `MicrosoftEdgeElevationService`, `edgeupdate`, `edgeupdatem`, `WSearch`, `RmSvc`, `lfsvc`. Desativá-los pode impedir atualizações do Edge e afetar indexação, modo avião e localização. Só ajustes preserva serviços com DelayedAutoStart ativo.

**Integral** executa em seguida os módulos de jogos, políticas e limpeza, inclusive se os 93 valores já estiverem configurados. Tenta parar e desativar os 27 serviços, ativar um dos três planos de energia, modificar TCP em todas as interfaces, adicionar uma exclusão de steamapps ao Defender, gravar os valores do BAT inclusive sobre políticas locais existentes, atualizar diretivas, desligar a hibernação, apagar temporários e limpar o DNS. Os 44 valores do PowerShell estão incluídos nas políticas do BAT.

A exclusão da Steam reduz a proteção nessa pasta. A limpeza é permanente e ignora links, pastas inacessíveis e arquivos em uso que o Windows bloquear. Cada confirmação integral repete essas operações. **Restaurar** só recupera mudanças registradas pelo Winimize. Faça backup antes de aplicar. Em computadores gerenciados ou de gerenciamento indeterminado, a execução integral fica bloqueada.

A contagem final compara os 66 valores do Registro e os 27 serviços com os destinos originais. Um serviço precisa estar desativado e parado. A contagem não mede as operações adicionais, como a alteração das interfaces de rede ou a exclusão da Steam.

Quando o Windows protege um serviço em execução, a prévia indica **Protegido** e mantém o tipo de início. Uma restauração impedida por proteção continua sinalizada.

#### DoSvc no Máximo

1. Confira as linhas **Desativar DoSvc** e **DoSvc · desativar compartilhamento P2P**. O Winimize consulta o estado do serviço antes de aplicar. Para um DoSvc protegido, só tenta desativar o início se o serviço estiver parado e o Windows permitir. Não força a parada nem modifica a proteção. A desativação pode prejudicar downloads do Windows Update e da Store.
2. Se o serviço protegido está em execução, a prévia oferece a [política de download da Microsoft](https://learn.microsoft.com/pt-br/windows/client-management/mdm/policy-csp-deliveryoptimization#dodownloadmode) em modo HTTP, sem compartilhamento entre computadores. O DoSvc pode continuar rodando. O Winimize preserva uma política anterior e mostra eventuais restrições. Se houver acesso negado ao tentar desativar o serviço, a alternativa requer nova revisão. A tentativa de mudar o início só volta a ser oferecida após reiniciar.
3. Após uma mudança confirmada, reinicie e entre na mesma conta. Em **Relatório**, confira o tipo de início, o estado do serviço e a política, quando aplicável. A desativação só é confirmada com início desativado e serviço parado. A verificação é somente de leitura, sem repetir a otimização. Se o serviço tiver parado, abra **Otimização → Máximo** para conferir se uma nova tentativa está disponível.
4. **Restaurar** ou aplicar outro tipo recupera os valores anteriores gravados pelo Máximo e agenda uma conferência após reiniciar. Para desfazer apenas o DoSvc ou a política P2P, abra **Scripts originais e políticas → PC como admin → Restaurar itens**. Se fechar a janela administrativa após a restauração enquanto houver um relatório pendente, escolha se deseja substituí-lo pela verificação.

Quando há mudanças no PC, a janela administrativa confere a prévia e pede confirmação antes das gravações na conta. Cancelar essa etapa cancela a aplicação. Uma falha depois da confirmação pode resultar em aplicação parcial. Ao restaurar ou aplicar outro tipo, o aplicativo tenta desfazer apenas os ajustes adicionais que o Máximo gravou para esta conta. Alterações manuais anteriores e mudanças externas são preservadas.

Na execução **Integral**, a tentativa adicional de parar e desativar o DoSvc usa os comandos originais do BAT. O Windows pode negar a operação. A prévia e o histórico da etapa de ajustes não garantem a restauração das ações adicionais do BAT.

Novas instalações guardam a escolha e os valores originais em `%LOCALAPPDATA%\Winimize`. Contas que já usavam o aplicativo continuam usando `%LOCALAPPDATA%\OtimizadorWindows`. Preserve essa pasta para poder restaurar os ajustes. A opção de impedir a reabertura da sessão anterior é independente. O aplicativo não precisa continuar aberto e não reaplica as mudanças ao iniciar. Atualizações, políticas ou alterações manuais podem mudar os valores. Quando a escolha salva e o estado atual coincidem, a tela indica **Já aplicado**. Uma restrição ou uma falha aparece separadamente.

Nenhum tipo desinstala aplicativos nem executa os scripts legados. Os ajustes dependem da edição, das políticas e da versão do Windows ou do navegador. A confirmação de escrita no Registro não comprova redução de processos. A lista de apps opcionais e os valores usados estão em [Profiles.cs](../src/Winimize/Core/Profiles.cs).

Aplicar outro tipo de otimização restaura os ajustes exclusivos do tipo anterior que continuem com os valores gravados pelo aplicativo. A restauração preserva alterações externas detectadas e pode ser parcial quando um item deixa de estar disponível. Não recupera estados anteriores ao primeiro uso, nem reinstala aplicativos. As escolhas de **Inicialização** têm botão de restauração próprio.

**Desfazer itens** oferece restauração por recurso, categoria ou conjunto ainda ativo de uma aplicação. A prévia mostra os campos e os valores anteriores. O Winimize preserva uma alteração externa ou um destino não confirmado. Uma restauração parcial pode deixar diferenças entre o tipo salvo e o estado atual. Confira a prévia antes de reaplicar. As opções de inicialização continuam separadas.

As cópias anteriores continuam legíveis. Após uma gravação explícita, o histórico de restauração é protegido pela conta do Windows com DPAPI. Preserve a conta, o perfil e a pasta de dados. Outra conta ou uma versão anterior do aplicativo pode não conseguir ler o novo formato. O histórico de comparações é independente dessas cópias.

Em **Personalizado**, Copilot, Microsoft 365 Copilot, Teams e Clipchamp podem aparecer como opcionais quando há pacote registrado e permissão conhecida nesta conta. Eles não entram automaticamente em **Máximo**. Confirme a permissão nas Configurações depois da aplicação. Uma versão desktop pode exigir ajuste no próprio aplicativo. Preservar mensagens, lembretes e sincronização depende de manter as permissões necessárias.

### Inicialização e diagnóstico

A lista inclui Run, Run32, atalhos pessoais e comuns, tarefas de logon e pacotes. Programas com o mesmo caminho podem iniciar por mais de uma origem. Confira cada linha em **Detalhes**. A editora reconhecida é informativa.

Ao abrir **Inicialização**, a lista é consultada automaticamente. Em **Inicialização** aparece o estado para o próximo logon. Use **Ativar** ou **Desativar** na linha, ou selecione o programa e pressione Enter. Confira a prévia e confirme. A ação inversa restaura o estado original salvo pelo Winimize. Para desativar várias entradas, marque as caixas ou use **Marcar todos**. A seleção inclui apenas entradas ativas editáveis. Confira os nomes e as origens antes de confirmar. Use **Restaurar** para recuperar as preferências salvas. Use **Atualizar lista** após mudar uma opção fora do aplicativo.

HKLM, WOW6432Node e atalhos comuns afetam o computador. Desativar uma tarefa afeta todos os seus gatilhos e pode interromper atualizações. Desativar SecurityHealth pode ocultar avisos de segurança. Entradas temporárias RunOnce ficam na subchave Winimize.Disabled da mesma origem até a reativação, o que pode interromper instalações. O Winimize mantém em consulta estados desconhecidos ou controlados por política. O Windows pode negar alterações. Nenhuma entrada vem marcada.

O impacto do logon usa o registro local StartupInfo quando acessível e com associação única. **Detalhes** mostra a data e o custo observado. Um traço indica dado ausente ou ambíguo. A coluna de RAM mostra o maior processo ativo com o mesmo caminho, em MiB. O programa pode ter sido aberto manualmente. Desativar a entrada não encerra aplicativos. Revise o efeito no próximo logon. Em **Detalhes**, veja o caminho e a editora e confira a ação disponível.

**Diagnóstico** mede processos sem encerrá-los, orienta sobre abas inativas e modo de eficiência, consulta o WSL 2 e o Defender e aponta o guia do analisador da Microsoft. As orientações exigem ação manual nos programas correspondentes. O diagnóstico não altera as proteções do sistema.

Use **Analisar por 30 s** para coletar trinta intervalos, com tempo adicional para enumerar os processos. Na tabela, clique nos cabeçalhos para ordenar ou inverter a ordem. As barras comparam o consumo relativo de CPU e RAM. **Recomendações** abre as orientações da leitura e **Última análise** recupera o resultado durante a sessão. Confira CPU média, percentil 95 quando há pelo menos 24 intervalos válidos, memória residente, memória privada comprometida e taxa de entrada e saída. Essa taxa inclui operações que não acessam o disco. Processos inacessíveis ou encerrados podem ficar de fora. A prévia de 2,2 segundos continua disponível em **Medir processos**.

As recomendações consideram memória física, uso médio e atividade de processos observados. As sugestões baseadas em nomes são pistas. O usuário decide se quer revisar indexação, sincronização, WSL, navegadores ou programas de inicialização. Alterar as pastas sincronizadas do OneDrive pode retirar cópias locais. Confira o envio completo e o acesso na nuvem antes de qualquer mudança. A auditoria de tarefas indica repetições, horários e intervalos curtos. Durante dez minutos, a auditoria pode sinalizar a última execução de uma tarefa a até três segundos de uma leitura de CPU dez pontos percentuais acima da mediana. A coincidência não prova a causa. A CPU de um processo compartilhado não identifica o serviço responsável.

### Como conferir o resultado

1. Veja se o valor foi gravado e relido. Políticas da máquina e falhas de acesso ficam identificadas na prévia ou no resultado.
2. Confira a execução após entrar na mesma conta. O Winimize procura o estado atual dos alvos disponíveis. Um programa em execução pode ter outra origem.
3. Em **Relatório**, compare CPU, RAM, processos, serviços, tempo de inicialização quando disponível e estado das proteções consultáveis. Existe uma janela de dez amostras para cada lado. O coletor automático prepara a interface sem mostrá-la. A carga da sessão, o custo do Winimize e a variação normal ainda influenciam as leituras. Uma comparação isolada não demonstra causalidade.
4. Se o resultado ficar inconclusivo, **Medir novamente** permite uma leitura avulsa da mesma sessão por até 12 horas, quando não há nova alteração registrada ou medição pendente. A leitura avulsa não substitui o relatório. Ao aplicar uma segunda otimização com alterações, revise o aviso sobre substituição da comparação pendente.
5. **Histórico** conserva até dez comparações. **Últimas alterações** registra até dez operações locais. **Exportar métricas** grava apenas leituras e datas, sem comandos, nomes de programas ou identificadores de conta. Os registros locais de diagnóstico e resultado podem conter nomes de programas.

### Drivers

**Verificar drivers** inventaria os dispositivos de qualquer marca e identifica falhas locais. O código 28 indica driver ausente. A comparação de versões em Windows x64 ocorre sob demanda. O painel mostra o total efetivamente comparado. **Fontes** lista as consultas e possíveis falhas. **Detalhes** mostra a versão, a identificação de hardware, a origem e o momento da consulta.

| Fonte oficial | Critério de comparação automática |
| --- | --- |
| Dell e HP | Catálogo de metadados da fabricante para o modelo ou placa, edição compatível do Windows e identificação do dispositivo. Modelos Dell ambíguos exigem o código de sistema. |
| Lenovo | Descritores INF com identificadores e regras reconhecidas em várias categorias. |
| Acer e ASUS | Páginas específicas de produto com correspondência de modelo, Windows e componente. |
| NVIDIA | Linha GeForce Game Ready WHQL por código PCI e sistema. A lista mostra a versão comercial e os detalhes mantêm a versão do Windows. |
| AMD | Radeon RX compatível com a página do produto e a versão Windows Driver Store das notas oficiais. |
| Intel | Adaptadores Wi-Fi AX e BE com modelo e versão individual publicados na página. |
| Outras marcas reconhecidas | Busca tabelas de drivers no suporte oficial e em até uma página de modelo vinculada no mesmo domínio. Exige Windows x64 e identificação inequívoca do componente. |

Uma consulta pode retornar sem correspondência, por exemplo quando a marca exige uma ferramenta própria, usa uma página dinâmica ou publica apenas a versão de um pacote. Se uma fonte não responder, as outras continuam. Use **Abrir site oficial** quando disponível. Verificação manual, ausência de correspondência e consulta incompleta não confirmam que um driver está atualizado. Uma versão mais nova em uma das fontes deve ser conferida com as restrições do fabricante do PC.

O aplicativo usa uma lista de domínios HTTPS oficiais, rejeita redirecionamentos para outros hosts e não usa agregadores nem Windows Update. As consultas podem informar o modelo, o código público do componente e a versão do Windows. O programa não solicita número de série. Os arquivos CAB da HP e Dell contêm metadados XML temporários. Não há instalação, download de pacotes de drivers ou execução de comandos fornecidos pelos catálogos.

### Aplicativos do Windows

O painel exibe uma prévia local enquanto confirma as permissões da conta atual. Ao voltar à seção em até cinco minutos, a lista é reutilizada. Use **Atualizar lista** para forçar nova leitura. A revisão administrativa consulta todas as contas e componentes novamente antes de remover.

**Este módulo é independente do tipo de otimização.** Ao abrir a aba, o Windows é consultado automaticamente. A lista começa sem seleção. A coluna **Estado** mostra a presença do aplicativo. Marcar a caixa indica que você quer incluí-lo na revisão de remoção. **Marcar instalados** inclui apenas alvos automáticos presentes da lista original, sem incluir o Edge, itens protegidos, ausentes ou provisionados somente para contas futuras.

Use **Mostrar ausentes** para alternar a visualização. O estado vale para o alcance consultado. **Fora da remoção (8)** confere os oito aplicativos que devem ser mantidos. A ausência de um item não comprova que ele foi removido pelo Winimize. **Revisar todas as contas** permite consultar outras contas e recursos opcionais mesmo sem selecionar nada. A janela administrativa valida de novo as escolhas e exige confirmação separada para remover.

Antes de remover, faça backup dos dados, verifique sincronização e acessibilidade de cada usuário, salve o trabalho e encerre outras sessões. A confirmação exige digitar **REMOVER**. Pacotes compatíveis são removidos das contas existentes e do provisionamento para contas futuras. Recursos opcionais afetam o computador inteiro. Em **Detalhes**, veja a presença dos pacotes na conta consultada, em outras contas e no provisionamento quando disponíveis. A janela administrativa repete a consulta após a remoção. Confira os itens pendentes e a necessidade de reiniciar. Não há garantia contra reinstalações por atualizações, pela Store ou por políticas corporativas.

- Para Office 365 completo em MSI ou Clique para Executar, use **Detalhes** na janela normal e o desinstalador do Windows. Selecione a suíte completa, incluindo Word, Excel, PowerPoint e os demais aplicativos instalados. A assinatura continua ativa. O pacote da Store e o aplicativo central podem ser itens distintos.
- Edge, OneDrive, reconhecimento facial, Family e recursos de mídia exigem revisão manual. Respeite a disponibilidade de desinstalação do Edge e preserve WebView2. Confirme outra forma de entrada e o estado de sincronização antes de usar as ferramentas do Windows.
- Clipchamp, Store, Bloco de Notas moderno, Calculadora, Fotos, Media Player moderno, Câmera e Paint ficam fora dos alvos. Consulte o [catálogo completo](../src/Winimize/Core/Catalog.cs).
