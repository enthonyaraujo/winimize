# Scripts originais

> **Atenção** — A documentação abaixo descreve os scripts legados, que continuam independentes. As opções 1 e 2 do BAT tentam adicionar uma exclusão da Steam ao Defender. A opção 5 também pode modificar exclusões. O BAT pode alterar serviços e políticas de atualização. As proteções do executável não se aplicam ao abrir esses arquivos diretamente.

Para usar a interface atual, consulte o [guia do Winimize](../docs/USO.md). Estes arquivos preservam a versão anterior do projeto.

## Arquivos

- `Otimizador_Gamer.bat` contém o menu antigo e solicita privilégios de administrador.
- `executar_otimizar_gpedit.bat` chama `otimizar_gpedit.ps1` a partir da própria pasta. Mantenha os dois arquivos juntos.

## Menu do script original

```text
==============================================================================
              SUPER OTIMIZADOR DO WINDOWS - JOGOS E DESEMPENHO
==============================================================================
  [1] SUPER OTIMIZACAO COMPLETA (Recomendado - Aplica TODOS os Modulos)
  [2] Apenas Jogos e Baixa Latencia (HAGS, Nagle, Input Lag, Throttling, Servicos)
  [3] Apenas Politicas GPEDIT e Privacidade (Telemetria, Widgets, Edge, Update)
  [4] Limpeza do Sistema (Liberar Espaco em Disco, Temp e Flush DNS)
  [5] Restaurar Sistema e Servicos ao Padrao de Fabrica do Windows
  [0] Sair
==============================================================================
```
