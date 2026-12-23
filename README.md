# Winimize

O Winimize é um aplicativo portátil para Windows x64. Acompanhe o uso de CPU e memória, revise o que inicia com o Windows e veja o efeito de cada ajuste antes de aplicá-lo.

[**Baixar Winimize.exe para Windows x64**](https://github.com/enthonyaraujo/winimize/releases/latest/download/Winimize.exe) · [Notas da versão 1.4.0 e SHA-256](https://github.com/enthonyaraujo/winimize/releases/tag/1.4.0)

![Painel do Winimize com dados de exemplo](docs/screenshots/painel.png)

## Novidades da versão 1.4.0

- **Inicialização** permite ativar e desativar programas da conta e do computador, atalhos, tarefas de logon e entradas de pacotes. Use **Marcar todos** para revisar as entradas ativas editáveis antes de confirmar. **Restaurar** recupera as preferências salvas.
- **Máximo** passa a incluir 93 ajustes, com 27 serviços. Entram três serviços do Edge, Windows Search, gerenciamento de rádio e geolocalização.

**Antes de aplicar** — Desativar uma tarefa afeta todos os seus gatilhos. Pausar RunOnce pode interromper instalações. Desativar serviços do Edge pode impedir atualizações de segurança. O Windows pode recusar alterações.

### DoSvc no modo Máximo

Na etapa **Só ajustes**, a prévia identifica serviços protegidos pelo Windows. Para o serviço de Otimização de Entrega (**DoSvc**), a ação depende do estado encontrado.

| Estado do DoSvc protegido | O que o Winimize faz |
| --- | --- |
| Parado | Tenta desativar a inicialização se o Windows permitir. |
| Em execução | Oferece desativar o compartilhamento de arquivos entre computadores (P2P). O serviço continua disponível para downloads via HTTP. |

**Como conferir o resultado** — Após reiniciar, abra **Relatório** e confira separadamente o tipo de inicialização, o estado do serviço e a política de compartilhamento. Se o P2P foi desativado, é normal que o DoSvc continue em execução. A restauração recupera os valores anteriores registrados pelo Winimize.

Em **Integral**, o BAT também tenta parar e desativar o DoSvc. O Windows pode recusar a operação. **Restaurar** só recupera mudanças registradas pelo Winimize.

## Como usar

1. Abra **Winimize.exe** e autorize a execução como administrador quando o Windows solicitar. O executável portátil requer Windows PowerShell e ainda não tem assinatura digital.
2. Em **Otimização**, escolha **Conservador**, **Personalizado** ou **Máximo**. Confira as ações e os efeitos antes de clicar em **Aplicar otimização** ou **Aplicar Máximo**.
3. Se uma comparação tiver sido agendada, reinicie o computador quando for conveniente e entre na mesma conta. Consulte o resultado em **Relatório**.

Para investigar o consumo antes de escolher, abra **Diagnóstico → Analisar por 30 s** e **Inicialização → Verificar entradas**. Confira os programas com maior impacto e marque individualmente os que deseja impedir de abrir no logon. **Relatório** reúne comparações recentes e exporta métricas em JSON.

**Máximo → Aplicar Máximo → Integral** inclui os 93 ajustes e executa a sequência da opção 1 do BAT. Pode sobrescrever políticas, parar serviços, restringir atualizações, reduzir o isolamento de serviços, afetar controles parentais, adicionar uma exclusão da Steam no Defender e apagar temporários permanentemente. **Só ajustes** mantém a aplicação anterior do Winimize, sem a etapa do BAT. A remoção de aplicativos continua separada.

Em **Otimização → Scripts originais e políticas**, escolha entre 47 políticas, 19 ajustes de jogos e 27 serviços. **Marcar todos** seleciona os itens disponíveis no escopo aberto. **PC como admin** abre uma janela separada para o computador. **Energia e limpeza** reúne as ações de manutenção.

Consulte o [guia de uso](docs/USO.md) para entender os tipos de otimização, a restauração, as fontes oficiais de drivers e os limites de cada operação.

## Compilar e publicar

Em Windows x64 com o SDK .NET 10, feche o Winimize e execute na raiz do repositório.

```powershell
.\tools\Publish.ps1
```

O script compila a solução, executa os testes básicos e publica um único arquivo em `dist/Winimize.exe`. As publicações seguintes atualizam o mesmo arquivo.

## Organização

| Caminho | Conteúdo |
| --- | --- |
| [src/Winimize](src/Winimize/) | Projeto C# e Windows Forms, recursos visuais e scripts incorporados |
| [tests](tests/) | Testes do aplicativo, da interface e dos catálogos |
| [tools](tools/) | Publicação local e geração do ícone |
| [docs](docs/) | [Desenvolvimento](docs/DESENVOLVIMENTO.md), [interface](docs/DESIGN.md) e guia de uso |
| [legacy](legacy/) | Menu BAT, PowerShell, lançador e guia incorporados ao Winimize |

**Atenção aos scripts antigos.** A opção **Executar scripts** abre o menu completo do BAT ou inicia o PowerShell original após confirmação. Essa execução ignora a seleção e o histórico da tabela. Pode alterar exclusões do Defender, restringir atualizações, interromper serviços e apagar arquivos. Consulte o [guia de uso](docs/USO.md).

[Histórico de alterações](CHANGELOG.md)
