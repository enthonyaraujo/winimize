# Desenvolvimento

Use Windows x64 e o SDK .NET 10. Abra [Winimize.slnx](../Winimize.slnx) no Visual Studio ou execute os comandos a partir da raiz do repositório.

## Onde alterar o código

| Pasta em [src/Winimize](../src/Winimize/) | Responsabilidade |
| --- | --- |
| [Core](../src/Winimize/Core/) | Regras de otimização, histórico, restauração e catálogo de aplicativos |
| [Services](../src/Winimize/Services/) | Registro do Windows, armazenamento local, métricas, relatórios e execução de scripts |
| [Drivers](../src/Winimize/Drivers/) | Correspondência de dispositivos e consultas aos fabricantes |
| [UI](../src/Winimize/UI/) | Janela principal e navegação, com uma tela por arquivo em `Pages/` e controles compartilhados em `Controls/` |
| [Scripts](../src/Winimize/Scripts/) | Scripts PowerShell incorporados ao executável |
| [Assets](../src/Winimize/Assets/) | Fonte vetorial do ícone e arquivos ICO e PNG |

O leitor em `Services/Scripts.cs` localiza os recursos `Winimize.Scripts.<nome>.ps1`. O projeto também incorpora os arquivos originais em `Legacy.<arquivo>`. O catálogo valida os destinos dos ajustes e os testes conferem os comandos revisados. `Services/OriginalScripts.cs` usa apenas nomes fixos incorporados. A janela elevada exige confirmação antes de executar e remove os arquivos temporários ao terminar. Os testes de interface e planejamento não executam os scripts.

## Compilar e testar

```powershell
dotnet build Winimize.slnx -c Release
dotnet run --project tests -c Release
dotnet run --project tests -c Release -- --ui --local
dotnet run --project tests -c Release -- --measure
dotnet run --project tests -c Release -- --measure --soak
dotnet run --project tests -c Release -- --survey
```

O projeto de testes é um executável. O comando sem parâmetros usa um Registro simulado. `--ui` gera capturas em `artifacts/`, `--local` testa consultas de leitura e `--measure` mede a janela fora da tela. Os resultados de CPU e RAM incluem o processo de teste. Os testes não aplicam otimizações nem desinstalam produtos.

A opção `--soak` com `--measure` mede 60 segundos em cada estado e alterna 20 vezes entre seções. A opção `--survey` executa a prévia rápida, o cancelamento, a análise longa de processos e a coleta local de dez amostras. Os testes de histórico protegem dados sintéticos em memória. Não execute outra compilação enquanto os testes estiverem abertos.

Para testar consultas externas aos fabricantes, use os comandos opcionais abaixo.

```powershell
dotnet run --project tests -c Release -- --lenovo
dotnet run --project tests -c Release -- --drivers
```

A opção `--lenovo` consulta um catálogo de exemplo. A opção `--drivers` consulta os fabricantes do equipamento local e catálogos de exemplo da Dell, HP, ASUS e AMD.

## Publicar localmente

Se alterar `Assets/Marca.xaml`, execute `.\tools\BuildIcon.ps1` para regenerar o ICO e o PNG. Os arquivos gerados acompanham o código e dispensam essa etapa nas compilações de rotina.

Feche o Winimize e execute `.\tools\Publish.ps1`. O script compila a solução em Release, executa os testes básicos e atualiza `dist/Winimize.exe`. O Git ignora `dist/`, `artifacts/`, `bin/` e `obj/`. A captura em `docs/screenshots/` é uma cópia revisada para o README. Revise as imagens de teste antes de publicá-las, pois algumas telas podem exibir dados da máquina.

## Critérios para novos ajustes

- Mantenha escopo, impacto e destino na lista interna. Exija cópia válida antes de gravar e preserve políticas, tipos inesperados e mudanças externas. Confira compatibilidade, permissão, notificações e restauração de cada nova família antes de propor inclusão em Máximo.
- Para estimar benefício, alterne cinco pares sem mudança e cinco pares com um ajuste isolado por cenário. Mantenha versões, arquivos, alimentação e tempo desde o logon constantes. Compare dispersão, capacidade de resposta e tempo de abertura. Repita se as distribuições se sobrepuserem.
- Use máquinas físicas com diferentes capacidades de RAM para confirmar consumo. Em VMs descartáveis, simule interrupção, duas contas, falhas de gravação, tarefa expirada e acesso negado. Confira os arquivos, Registro, serviços, tarefas e proteções antes e depois.

## Limites da validação

**Validação pendente em máquinas virtuais descartáveis de Windows 10 e 11** — testar aplicação e restauração após logon, medição após reinicialização, cancelamento da tarefa, desinstalação em duas contas existentes e uma nova, verificação dos oito aplicativos preservados e manutenção do acesso de cada usuário. Não há garantia de redução de consumo ou de ausência de impactos.
