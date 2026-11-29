# Plano — 001 Projetos: datas e nível de uso de IA

> Spec: `.specs/001-project-timeline-ai-fields.md`
> Data: 2026-11-29

## Objetivo

Adicionar `startDate`, `endDate` e `aiUsage` ao recurso `Project` (leitura e escrita), com validação no service, migration reversível que preserva os projetos existentes, contrato atualizado em `.docs/ARCHITECTURE.md` e no Swagger.

## Critérios de aceitação

Os da seção 14 da spec:

1. `GET /projects/{id}` retorna `"startDate": "2024-03-01"`, `"endDate": "2024-06-01"` (ou `null`) e `"aiUsage": "assisted"`.
2. `POST` com `startDate` `2024-03-15`, sem `endDate` e `aiUsage` `Generated` → `201`; leitura devolve `2024-03-01`, `null`, `generated`.
3. `startDate` ausente, `endDate` anterior ao início, data futura ou `aiUsage` inválido → `400` com `{ "message": "…" }` em português e nada gravado (vale para `POST` e `PUT`).
4. Migration: projetos existentes mantêm os campos, ficam com datas `null` e `aiUsage` `none`; o `Down` remove as três colunas.
5. Site atual continua funcionando (só campos adicionados na leitura).
6. `.docs/ARCHITECTURE.md` e Swagger descrevem os campos e regras.

## Decisões de desenho

- **Entidade**: `DateOnly? StartDate`, `DateOnly? EndDate` (coluna Npgsql `date`) e `string AiUsage` obrigatório (coluna `text NOT NULL DEFAULT 'none'` na migration).
- **InputDto**: datas e `aiUsage` como `string?`, para que formato inválido gere `400` com mensagem em português (com `DateOnly?` o model binding devolveria `ProblemDetails` em inglês).
- **Validação e normalização no `ProjectService`** (regra de negócio testável no service): dia normalizado para `01`; data posterior ao mês atual → erro; `endDate < startDate` → erro; `aiUsage` em minúsculas e restrito a `none|assisted|generated`.
- **"Mês atual"**: obtido de `TimeProvider` (injetado; `TimeProvider.System` em produção, relógio fixo nos testes), em UTC.
- **Resultado de escrita**: `ProjectWriteResult` (sucesso com id, inválido com mensagem, não encontrado). Evita exceções para fluxo de controle e evita devolver `ex.Message` (proibido em `DEVELOPMENT.md`). O controller só mapeia para `201`/`200`/`400`/`404`.
- **Swagger**: habilitar `EnableAnnotations()` (as anotações existentes estavam inertes), `[SwaggerSchema]` nos DTOs e `[SwaggerResponse]` nas ações de escrita.
- **Testes de endpoint**: `WebApplicationFactory<Program>` com EF Core InMemory e relógio fixo; requer `public partial class Program {}` em `Program.cs`.

## Passos

1. Criar `ApiProjetos.Tests` (xUnit) e adicionar à solução; escrever os testes (vermelho).
2. Entidade `Project`: novos campos.
3. Migration manual `20261129120000_AddProjectDatesAndAiUsage` (+ Designer) e atualização do `PostgreDBSettingsModelSnapshot`.
4. DTOs: `ProjectInputDto` (strings) e `ProjectOutputDto` (`DateOnly?`, `string`).
5. `ProjectWriteResult` e validação/normalização no `ProjectService` (com `TimeProvider`).
6. `ProjectController`: mapear `400`; anotações Swagger.
7. `Program.cs`: `TimeProvider`, `EnableAnnotations()`, `public partial class Program`.
8. Docs: contrato em `ARCHITECTURE.md`, ADR `adrs/0001-…`, status da spec.

## Arquivos

| Ação | Arquivo |
|---|---|
| Alterar | `ApiProjetos/Domains/Entities/Project.cs` |
| Alterar | `ApiProjetos/Services/Projects/ProjectInputDto.cs`, `ProjectOutputDto.cs`, `ProjectService.cs` |
| Criar | `ApiProjetos/Services/Projects/ProjectWriteResult.cs` |
| Alterar | `ApiProjetos/Controllers/ProjectController.cs`, `ApiProjetos/Program.cs` |
| Criar | `ApiProjetos/Migrations/20261129120000_AddProjectDatesAndAiUsage.cs` e `.Designer.cs` |
| Alterar | `ApiProjetos/Migrations/PostgreDBSettingsModelSnapshot.cs` |
| Criar | `ApiProjetos.Tests/*` e entrada em `ApiProjetos.sln` |
| Alterar | `.docs/ARCHITECTURE.md`, `.specs/001-project-timeline-ai-fields.md` |
| Criar | `adrs/0001-project-dates-and-ai-usage.md` |

## Testes

- **Service (InMemory)**: criação válida com normalização do dia e `aiUsage` em minúsculas; `endDate` igual ao mês de início; mês atual aceito; cada erro (`startDate` ausente, formato inválido, futura, `endDate` futura, `endDate` anterior, `aiUsage` ausente/inválido) sem gravar; `Update` valida e normaliza; `Update` inexistente; leitura de projetos sem datas (`null`/`none`); ordem da lista preservada.
- **Endpoints (`WebApplicationFactory`)**: `GET` com campos (critério 1); `POST` válido → `201` e leitura (critério 2); `400` com `message` e nada gravado; `PUT` inválido → `400`; HMAC `401`/`403`.
- **Migration**: operações de `Up`/`Down`; snapshot sem mudanças pendentes (`HasPendingModelChanges`); teste em PostgreSQL limpo (aplica até a migration anterior, insere projeto, aplica `Up`, confere valores, aplica `Down`, confere colunas removidas) — executado só quando `APIPROJETOS_TEST_POSTGRES` estiver definido.

## Impacto no contrato e no `my-website`

Leitura: apenas campos novos (compatível). Escrita: `startDate` e `aiUsage` passam a ser obrigatórios em `POST`/`PUT` (só o dono escreve; o site não usa escrita). Consumidores: specs `011`, `012`, `013` do `my-website`.

## Riscos e dúvidas

- Sem SDK .NET no ambiente de implementação: build, testes e geração da migration não puderam ser executados; o dono deve rodar o QA localmente.
- "Mês atual" em UTC: na virada do mês pode haver diferença de algumas horas em relação a Brasília (aceitável; registrado no ADR).
- `aiUsage` `none` por padrão em projetos antigos: preencher antes de publicar o frontend (risco da spec).
