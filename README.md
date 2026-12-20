# Winimize

O Winimize é um aplicativo portátil para Windows x64. Acompanhe o uso de CPU e memória, revise o que inicia com o Windows e veja o efeito de cada ajuste antes de aplicá-lo.

![Painel do Winimize com dados de exemplo](docs/screenshots/painel.png)

## Como usar

1. Abra **Winimize.exe**. A versão de avaliação é autossuficiente e ainda não tem assinatura de código. Para executar o aplicativo, basta o Windows com o Windows PowerShell disponível.
2. Em **Otimização**, escolha **Conservador**, **Personalizado** ou **Máximo**. Confira as ações e os efeitos, depois clique em **Aplicar otimização**.
3. Se uma comparação tiver sido agendada, reinicie o computador quando for conveniente e entre na mesma conta. Consulte o resultado em **Relatório**.

Para investigar o consumo antes de escolher, abra **Diagnóstico → Analisar por 30 s** e **Inicialização → Verificar entradas**. Confira os programas com maior impacto e marque individualmente os que deseja impedir de abrir no logon. **Relatório** reúne comparações recentes e exporta métricas em JSON.

Os ajustes de desempenho preservam o Defender e as atualizações do Windows. A remoção de aplicativos é uma ação independente e pode apagar dados locais. Restaurar ajustes de desempenho não reinstala aplicativos.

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
| [legacy](legacy/) | Scripts originais, independentes do Winimize |

**Atenção aos scripts antigos.** Os arquivos em `legacy/` podem alterar exclusões do Defender, serviços e políticas de atualização. O Winimize não os executa. Consulte os [avisos do legado](legacy/README.md) antes de abrir esses arquivos.

[Histórico de alterações](CHANGELOG.md)
