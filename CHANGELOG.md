# Histórico do Winimize

## 1.4.0

- **Inicialização** permite ativar e desativar programas da conta e do computador, atalhos, tarefas de logon e entradas de pacotes. Use **Marcar todos** para revisar as entradas ativas editáveis antes de confirmar. **Restaurar** recupera as preferências salvas.
- **Máximo** passa a incluir 93 ajustes, com 27 serviços. Entram três serviços do Edge, Windows Search, gerenciamento de rádio e geolocalização.

**Antes de aplicar** — Desativar uma tarefa afeta todos os seus gatilhos. Pausar RunOnce pode interromper instalações. Desativar serviços do Edge pode impedir atualizações de segurança. O Windows pode recusar alterações.

## 1.3.2

### Novidades

- Em **Otimização → Máximo → Aplicar Máximo**, escolha **Integral** para incluir a sequência da opção 1 do BAT ou **Só ajustes** para manter o comportamento anterior. A execução integral também está disponível quando os ajustes já conferem.
- O resultado da execução integral compara 66 valores do Registro e 21 serviços com os destinos do BAT. Para um serviço contar como desativado, ele precisa estar parado e com a inicialização desativada. O Windows pode recusar alterações, inclusive no DoSvc.
- A interface indica carregamentos e mostra o progresso do diagnóstico a cada uma das 30 amostras. As animações ficam ativas por padrão e podem ser desligadas em **Aparência**. A contagem continua visível.
- A aplicação e a restauração de ajustes agora usam processamento em segundo plano para manter a janela responsiva.

### Antes de escolher Integral

**Faça backup e feche os demais programas.** A etapa adicional tenta parar serviços, substituir políticas locais, restringir atualizações, alterar TCP e energia, desativar a hibernação e adicionar uma exclusão da Steam ao Defender. Essa exclusão reduz a proteção da pasta de jogos. A limpeza de temporários é permanente e se repete a cada execução integral.

**Restaurar** só recupera mudanças registradas pelo Winimize. A contagem dos 87 itens não confirma as operações adicionais de rede, energia, limpeza ou a exclusão da Steam.

## 1.3.1

- O painel solicita permissão de administrador ao abrir. Cancelar encerra a abertura. O relatório automático após o logon continua sem solicitar elevação.
- O modo **Máximo** confere a proteção e o estado do DoSvc. Se estiver protegido, só tenta desativar o início quando o serviço está parado e o Windows permite. O Winimize não força a parada nem remove a proteção.
- Para o DoSvc protegido em execução, a prévia oferece desligar o compartilhamento P2P. Essa política mantém o serviço disponível para downloads HTTP.
- O relatório após reiniciar distingue o tipo de início, o estado do serviço e a política de compartilhamento. A restauração recupera as configurações registradas pelo Winimize.
- A prévia identifica serviços protegidos. O resultado deixa de exibir duas falhas para a mesma recusa de acesso.

## 1.3.0

### Novidades

- O tipo **Máximo** inclui 47 políticas, 19 ajustes de jogos e 21 serviços. A prévia mostra as mudanças da conta e do computador, com confirmação administrativa para o PC. Quem já usava o Máximo precisa revisar e aplicar a nova seleção para incorporar os ajustes.
- **Scripts originais e políticas** permite revisar ajustes individuais, marcar todos os disponíveis e restaurar valores por escopo. **Energia e limpeza** reúne as ações de manutenção.
- Ao trocar de tipo, o Winimize tenta restaurar apenas as mudanças adicionais registradas pelo Máximo para a conta. O relatório verifica os valores após reiniciar.
- A tela **Inicialização** mostra o estado dos programas e permite ativar ou desativar entradas compatíveis. O diagnóstico de consumo ganhou uma tabela ordenável e a tela de aplicativos reutiliza o inventário ao reabrir.

### Antes de aplicar

- **Máximo** pode restringir atualizações, reduzir o isolamento de serviços e afetar controles parentais. Ele preserva o Defender e suas exclusões.
- **Executar scripts** é uma ação separada. A execução integral pode alterar exclusões do Defender, interromper serviços e apagar arquivos. Ela ignora a seleção da tabela e não cria o histórico de restauração do Winimize.

## 1.2.0

- A inicialização mostra impacto no logon e RAM quando há dados confiáveis. Para desativar uma entrada, o Winimize verifica a origem, a assinatura e a editora.
- O diagnóstico de 30 intervalos analisa CPU, memória e E/S. A auditoria relaciona tarefas recentes a picos de CPU para revisão.
- O tipo Personalizado oferece mais opções de segundo plano para pacotes compatíveis. A remoção de aplicativos inclui uma nova verificação por conta e provisionamento.
- É possível desfazer ajustes por item, categoria ou operação. Após uma gravação, a conta do Windows protege o histórico de restauração. Versões antigas podem não conseguir ler o novo formato.
- O relatório compara amostras de consumo, registra até dez comparações e exporta métricas em JSON. A verificação pós-logon também atende às mudanças na inicialização.
- O painel adia consultas de hardware e permite atualizá-las sob demanda. As consultas de drivers em sites oficiais podem ser canceladas.

## 1.1.0

### Aplicativo

- Executável portátil para Windows x64, com painel de hardware e monitoramento de recursos.
- Otimização conservadora, personalizada ou máxima, com prévia, restauração e comparação após reiniciar.
- Revisão individual de aplicativos e entradas de inicialização, diagnóstico e consulta de drivers em fontes oficiais.

### Repositório

- A solução reúne o aplicativo em `src/Winimize/` e os testes em `tests/`.
- Os três scripts originais foram movidos para `legacy/` sem alteração de conteúdo. Atualize os atalhos que apontavam para a raiz.
- A publicação local gera `dist/Winimize.exe`.
