# Guia do Winimize

## Primeiros passos

1. Abra **Winimize.exe** normalmente. A tela **Início** mostra os dados do computador. Use o botão no topo do menu para recolher ou expandir os rótulos. Em **Aparência**, escolha **Windows** para acompanhar o modo claro ou escuro dos aplicativos do sistema. Para manter um tema fixo, escolha **Grafite** (padrão), **Preto** ou **Claro**. O aplicativo lembra o tema.
2. Abra **Otimização** pelo menu ou pelo cartão em **Início**. Escolha **Conservador**, **Personalizado** ou **Máximo**. A lista mostra o que vai mudar, o que será mantido e o que já está configurado. No tipo Personalizado, marque o que quer desativar ou limitar. **Ver detalhes** explica os efeitos. Trocar a seleção na tela não grava nada.
3. Feche os demais programas e clique uma vez em **Aplicar otimização**. Se houver mudanças, a medição inicial dura dez segundos. Os ajustes ficam salvos para a conta atual ao fechar o executável e após reiniciar. Alguns só entram em vigor no próximo logon. Se tudo já estiver configurado, o aplicativo salva apenas a escolha e preserva qualquer medição pendente. Reinicie quando for conveniente e entre na mesma conta para concluir uma comparação agendada.
4. Em **Relatório**, verifique o resultado ou cancele uma coleta pendente. O agendador tenta iniciar uma cópia temporária sem elevação, com gatilho de logon válido por sete dias. Ao concluir, o aplicativo tenta remover a tarefa e a cópia. Se a tarefa expirar, houver bloqueios ou a coleta falhar, verifique a pendência nessa seção. Uma restrição do Agendador pode impedir a comparação automática.

### Indicadores do painel

A cada três segundos, o painel atualiza CPU, GPU, RAM, processos, tempo ligado e tráfego de rede. O monitoramento pausa ao minimizar ou mudar de seção. A GPU indica o mecanismo mais ocupado entre as placas. A rede soma envio e recebimento dos adaptadores ativos. Um traço indica que a leitura ainda não está disponível.

Ao abrir a janela, o aplicativo consulta o hardware, a capacidade e o espaço livre da unidade do Windows, as entradas distintas do menu Iniciar e os serviços em execução. A contagem de **Aplicativos** pode ser diferente do número de itens disponíveis para remoção. Clique nos cartões para abrir os detalhes ou a seção correspondente.

### Tipos de otimização e restauração

| Tipo | Efeito nesta conta |
| --- | --- |
| Conservador | Solicita ao Edge que dispense o pré-carregamento. A abertura inicial pode demorar mais. |
| Personalizado | Permite selecionar os ajustes individualmente, incluindo efeitos visuais e permissões de segundo plano conhecidas. |
| Máximo | Acrescenta restrições ao Edge após fechar, oculta o atalho de Widgets no Windows 11, reduz animações e transparência e limita os aplicativos opcionais reconhecidos. Pode interromper notificações e sincronização. |

Novas instalações guardam a escolha e os valores originais em `%LOCALAPPDATA%\Winimize`. Contas que já usavam o aplicativo continuam usando `%LOCALAPPDATA%\OtimizadorWindows`. Preserve essa pasta para poder restaurar os ajustes. A opção de impedir a reabertura da sessão anterior é independente. O aplicativo não precisa continuar aberto e não reaplica as mudanças ao iniciar. Atualizações, políticas ou alterações manuais podem mudar os valores. Quando a escolha salva e o estado atual coincidem, a tela indica **Já aplicado**. Uma restrição ou uma falha aparece separadamente.

Nenhum tipo desinstala aplicativos nem executa os scripts legados. Os ajustes dependem da edição, das políticas e da versão do Windows ou do navegador. A confirmação de escrita no Registro não comprova redução de processos. A lista de apps opcionais e os valores usados estão em [Profiles.cs](../src/Winimize/Core/Profiles.cs).

Aplicar outro tipo de otimização restaura os ajustes exclusivos do tipo anterior que continuem com os valores gravados pelo aplicativo. A restauração preserva alterações externas detectadas e pode ser parcial quando um item deixa de estar disponível. Não recupera estados anteriores ao primeiro uso, nem reinstala aplicativos. As escolhas de **Inicialização** têm botão de restauração próprio.

### Inicialização e diagnóstico

As entradas de Run, atalhos e tarefas de logon visíveis podem repetir executável e argumentos. A comparação é uma pista para revisar a origem. Só entradas opcionais reconhecidas da conta atual permitem desativação individual. Confira o resultado no próximo logon. Entradas de terceiros desconhecidas, serviços e tarefas são apenas inventariados. Nenhum dos 21 serviços antigos foi validado para desativação automática.

**Diagnóstico** mede processos sem encerrá-los, orienta sobre abas inativas e modo de eficiência, consulta o WSL 2 e o Defender e aponta o guia do analisador da Microsoft. As orientações exigem ação manual nos programas correspondentes. A interface preserva Defender, exclusões, firewall, atualizações e isolamento dos serviços.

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

**Este módulo é independente do tipo de otimização.** Ao abrir a aba, o Windows é consultado automaticamente. A lista começa sem seleção. A coluna **Estado** mostra a presença do aplicativo. Marcar a caixa indica que você quer incluí-lo na revisão de remoção. **Marcar instalados** inclui apenas alvos automáticos presentes da lista original, sem incluir o Edge, itens protegidos, ausentes ou provisionados somente para contas futuras.

Use **Mostrar ausentes** para alternar a visualização. O estado vale para o alcance consultado. **Fora da remoção (8)** confere os oito aplicativos que devem ser mantidos. A ausência de um item não comprova que ele foi removido pelo Winimize. **Revisar todas as contas** permite consultar outras contas e recursos opcionais mesmo sem selecionar nada. A janela administrativa valida de novo as escolhas e exige confirmação separada para remover.

Antes de remover, faça backup dos dados, verifique sincronização e acessibilidade de cada usuário, salve o trabalho e encerre outras sessões. A confirmação exige digitar **REMOVER**. Pacotes compatíveis são removidos das contas existentes e do provisionamento para contas futuras. Recursos opcionais afetam o computador inteiro. Consulte os resultados por item. Não há garantia contra reinstalações por atualizações, pela Store ou por políticas corporativas.

- Para Office 365 completo em MSI ou Clique para Executar, use **Detalhes** na janela normal e o desinstalador do Windows. Selecione a suíte completa, incluindo Word, Excel, PowerPoint e os demais aplicativos instalados. A assinatura continua ativa. O pacote da Store e o aplicativo central podem ser itens distintos.
- Edge, OneDrive, reconhecimento facial, Family e recursos de mídia exigem revisão manual. Respeite a disponibilidade de desinstalação do Edge e preserve WebView2. Confirme outra forma de entrada e o estado de sincronização antes de usar as ferramentas do Windows.
- Clipchamp, Store, Bloco de Notas moderno, Calculadora, Fotos, Media Player moderno, Câmera e Paint ficam fora dos alvos. Consulte o [catálogo completo](../src/Winimize/Core/Catalog.cs).
