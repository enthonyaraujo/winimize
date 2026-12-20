# Histórico do Winimize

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
