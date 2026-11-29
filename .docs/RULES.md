# Regras de trabalho

Fluxo obrigatório para toda tarefa de desenvolvimento.

## 1. Entender

1. Leia a descrição da tarefa e os docs relevantes (ver `AGENTS.md`). Se a tarefa vier de uma spec do `my-website` (`.specs/`), leia-a também.
2. Use a skill `feature-concept` para fazer todas as perguntas necessárias até ter um entendimento completo e assertivo do que deve ser implementado. Não suponha requisitos: pergunte.

## 2. Planejar

Salve o plano **antes de escrever código** em:

```
.plans/<nome-da-tarefa>-plan.md     # ex.: .plans/add-project-tags-plan.md
```

Use um nome curto em kebab-case que descreva a tarefa. Se houver spec, use o nome do arquivo dela (ex.: `.plans/001-project-timeline-ai-fields-plan.md`).

O plano contém:

- Objetivo e critérios de aceitação.
- Passos de implementação, em ordem.
- Arquivos a criar/alterar.
- Testes a escrever (unitários e de integração).
- Impacto no contrato da API e no `my-website`, se houver.
- Riscos e dúvidas em aberto.

## 3. Implementar

Siga `DEVELOPMENT.md` (TDD e padrão Controller → Service → DbContext).

## 4. Validar

Execute `QA.md` até tudo passar.

## 5. Registrar decisões (ADR)

Ao final de cada tarefa, crie um ADR com as decisões arquiteturais tomadas:

```
adrs/NNNN-titulo-em-kebab-case.md     # numeração sequencial: 0001, 0002, …
```

Formato:

```md
# NNNN — Título

- Data: AAAA-MM-DD
- Status: Aceito

## Contexto
Problema e restrições.

## Decisão
O que foi decidido.

## Alternativas consideradas
Opções descartadas e por quê.

## Consequências
Impactos positivos, negativos e próximos passos.
```

## 6. Relatório final

Ao final de cada interação, apresente nesta ordem:

1. **Decisões arquiteturais**: resumo do ADR e caminho do arquivo.
2. **QA manual**: lista de passos para validar a tarefa (ver checklist em `QA.md`).
3. **Arquivos modificados**: lista de arquivos criados, alterados e removidos.
4. **Pacotes instalados**: pacotes NuGet com versão (ou "nenhum").
5. **Racional**: por que cada decisão, implementação ou mudança foi feita.
