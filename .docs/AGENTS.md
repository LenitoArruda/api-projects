# AGENTS — ponto de entrada

Leia este arquivo primeiro. Ele define o que ler, em que ordem e quais regras são inegociáveis para agentes de código e pessoas que trabalham neste repositório.

## O projeto em uma frase

**api-projects** é a API REST (.NET) do portfólio pessoal bilíngue de Lenito Arruda: fornece habilidades e projetos para a SPA React **my-website** (repositório separado).

## Como interpretar estes documentos

- Os docs descrevem a stack, a arquitetura e as convenções **que o projeto já usa**. Eles são obrigatórios.
- Mantenha o padrão existente (Controller → Service → DbContext, num único projeto). Não introduza novas camadas, projetos ou padrões sem pedido explícito, e não refatore código fora do escopo da tarefa.
- Ordem de prioridade em caso de conflito: pedido explícito do usuário > descrição da tarefa > `RULES.md` > demais docs.

## Índice e ordem de leitura

| Arquivo | Conteúdo | Quando ler |
|---|---|---|
| `RULES.md` | Fluxo obrigatório de trabalho (plano, ADR, relatório final) | Sempre, antes de qualquer tarefa |
| `BUSINESS.md` | Produto, domínios e regras de negócio | Sempre, para entender o contexto |
| `ARCHITECTURE.md` | Stack, hospedagem, contrato da API, configuração | Antes de planejar |
| `DEVELOPMENT.md` | Princípios, estrutura da solução, fluxo de requisição, testes | Antes de escrever código |
| `QA.md` | Comandos de qualidade e checklist manual | Antes de concluir a tarefa |

Specs ficam em `.specs/NNN-slug.md` (mesmo template de 15 seções das specs do `my-website`; ordem geral em `my-website/.plans/000-portfolio-breakdown.md`). Specs que mudam o contrato da API citam a spec consumidora do frontend.

## Regras inegociáveis (resumo)

1. **Plano antes de código**, salvo em `.plans/` (ver `RULES.md`).
2. **TDD**: toda mudança termina com testes xUnit cobrindo o comportamento (ver `DEVELOPMENT.md`).
3. **QA verde** antes de entregar (ver `QA.md`).
4. **Contrato estável**: mudanças em rotas ou modelos JSON são coordenadas com o `my-website` na mesma entrega.
5. **Nunca versionar segredos** (connection strings, senhas, segredos HMAC).
6. **Relatório final** com ADR ao fim de cada tarefa (ver `RULES.md`).

## Skills

| Situação | Skill obrigatória |
|---|---|
| Planejamento de qualquer tarefa | `feature-concept` |

Para os demais contextos, procure uma skill do assunto antes de começar, por exemplo: .NET/ASP.NET Core, Entity Framework Core, PostgreSQL, segurança de APIs, testes.

Se uma skill obrigatória não estiver disponível no ambiente, informe o usuário e siga as diretrizes destes docs.
