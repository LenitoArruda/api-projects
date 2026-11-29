# Plano — 002 Skills: capacidades e uso por projeto

> Spec: `.specs/002-skill-capabilities-project-usage.md`
> Data: 2026-11-29

## Objetivo

Adicionar `capabilities`/`capabilitiesBr` à skill (leitura e escrita), `usage`/`usageBr` ao vínculo skill–projeto (rota própria de escrita) e a lista `projects` na leitura de `/skills`, com migration que preserva os vínculos, contrato em `.docs/ARCHITECTURE.md` e Swagger. Inclui script SQL idempotente para cadastrar as capacidades fornecidas pelo dono.

## Critérios de aceitação

Os da seção 14 da spec:

1. `GET /skills/{id}`: capacidades na ordem e `projects` com 2 itens (uso preenchido em um, `null` no outro), sem skills aninhadas.
2. `PUT /skills/{id}` com 16 capacidades, item vazio ou item de 151 caracteres → `400`, nada gravado (também `POST`).
3. Rota de uso com textos válidos → `200` e leitura mostra o uso; 501 caracteres → `400`; sem vínculo → `404`.
4. `usage` vazio apaga só o inglês (o português enviado permanece).
5. `PUT /projects/5` só com React: React mantém o uso e Node é desvinculada.
6. Migration aplicada e revertida mantém todos os vínculos.
7. `ARCHITECTURE.md` e Swagger descrevem campos novos, `projects` e a rota de uso; leitura de `/projects` não muda.

## Decisões de desenho

- **Junção explícita sobre a mesma tabela**: nova entidade `ProjectSkill` mapeada com `UsingEntity<ProjectSkill>` na tabela existente `ProjectSkill`. Propriedades `ProjectId`/`SkillId` com `HasColumnName("ProjectsId")`/`("SkillsId")`, mantendo PK `PK_ProjectSkill`, FKs `FK_ProjectSkill_Projects_ProjectsId`/`FK_ProjectSkill_Skills_SkillsId` e índice `IX_ProjectSkill_SkillsId`. A migration só adiciona colunas (sem drop/recreate). As navegações de salto `Project.Skills`/`Skill.Projects` continuam existindo, então `PUT /projects` (`skillIds`) segue igual: o EF remove só as linhas das skills retiradas e mantém as demais (com o uso).
- **Capacidades**: `List<string>` mapeada para `text[]` (array nativo do PostgreSQL via Npgsql), `NOT NULL` com default `ARRAY[]::text[]` na migration (skills existentes ficam com lista vazia). Ordem preservada pelo array.
- **Uso**: colunas `Usage`/`UsageBr` (`text`, nulas) em `ProjectSkill`; limite de 500 caracteres validado no service.
- **Validação no service** com resultado tipado: `SkillWriteResult` (mesmo formato de `ProjectWriteResult`; duplicação única aceita pela regra WET) para `POST`/`PUT /skills`; a rota de uso devolve `ProjectWriteResult`. Itens de capacidade e textos de uso são aparados (`Trim`); uso vazio/`null` vira `null`.
- **Rota de uso** em `ProjectController`/`ProjectService` (`PUT /projects/{projectId}/skills/{skillId}/usage`): valida antes de buscar (como no `PUT /projects`); um único `FindAsync` no vínculo cobre os três `404` (projeto, skill, sem vínculo). Semântica de substituição: os dois campos são gravados a cada chamada (ausente = `null` = apagar).
- **Leitura**: `SkillWithProjectsOutputDto` (herda de `SkillOutputDto`) em `GET /skills` e `GET /skills/{id}`; `SkillOutputDto` permanece inalterado dentro de `ProjectOutputDto` (leitura de `/projects` não muda). Itens de `projects` (`SkillProjectOutputDto`) ordenados por id do projeto. Consulta única com `Include(ProjectSkills).ThenInclude(Project)` e `AsNoTracking` (número fixo de consultas).
- **SkillController**: passa a seguir o `ProjectController` (sem `try/catch` que devolve `ex.Message`), já que todas as ações dele são tocadas.
- **Seed**: `scripts/seed/002-skill-capabilities.sql`, transação única, `UPDATE … FROM (VALUES …)` comparando `lower(btrim("Name"))` com uma lista de aliases por skill; skills inexistentes são ignoradas; reexecutável. Sem `usage` (não há texto de uso por projeto).

## Passos

1. Testes (vermelho): service de skills, rota de uso, preservação no `PUT /projects`, endpoints, migration.
2. Entidades: `ProjectSkill` (nova), `Skill.Capabilities`, `Skill.CapabilitiesBr`, `Skill.ProjectSkills`; `DbSet<ProjectSkill>` e `UsingEntity` em `PostgreDBSettings`.
3. Migration manual `20261129130000_AddSkillCapabilitiesAndProjectSkillUsage` (+ Designer) e snapshot.
4. DTOs de skill (entrada/saída), `SkillWriteResult`, validação no `SkillService`, leitura com projetos.
5. `ProjectSkillUsageInputDto`, `ProjectService.UpdateSkillUsage`, ação no `ProjectController`.
6. `SkillController` com mapeamento `400`/`404` e anotações Swagger.
7. Script de seed.
8. Docs: contrato em `ARCHITECTURE.md`, ADR `adrs/0002-…`, status da spec.

## Arquivos

| Ação | Arquivo |
|---|---|
| Criar | `ApiProjetos/Domains/Entities/ProjectSkill.cs` |
| Alterar | `ApiProjetos/Domains/Entities/Skill.cs`, `ApiProjetos/Models/PostgreDBSettings.cs` |
| Criar | `ApiProjetos/Migrations/20261129130000_AddSkillCapabilitiesAndProjectSkillUsage.cs` e `.Designer.cs` |
| Alterar | `ApiProjetos/Migrations/PostgreDBSettingsModelSnapshot.cs` |
| Alterar | `ApiProjetos/Services/Skills/SkillInputDto.cs`, `SkillService.cs` |
| Criar | `ApiProjetos/Services/Skills/SkillWithProjectsOutputDto.cs`, `SkillProjectOutputDto.cs`, `SkillWriteResult.cs` |
| Criar | `ApiProjetos/Services/Projects/ProjectSkillUsageInputDto.cs` |
| Alterar | `ApiProjetos/Services/Projects/ProjectService.cs`, `ApiProjetos/Controllers/ProjectController.cs`, `ApiProjetos/Controllers/SkillController.cs` |
| Criar | `ApiProjetos.Tests/Services/SkillServiceTests.cs`, `ApiProjetos.Tests/Services/ProjectSkillUsageTests.cs`, `ApiProjetos.Tests/Endpoints/SkillEndpointsTests.cs`, `ApiProjetos.Tests/Migrations/AddSkillCapabilitiesAndProjectSkillUsageMigrationTests.cs` |
| Alterar | `ApiProjetos.Tests/Migrations/AddProjectDatesAndAiUsageMigrationTests.cs` (deixa de ser a última migration) |
| Criar | `scripts/seed/002-skill-capabilities.sql` |
| Alterar | `.docs/ARCHITECTURE.md`, `.specs/002-skill-capabilities-project-usage.md` |
| Criar | `adrs/0002-skill-capabilities-and-project-skill-usage.md` |

## Testes

- **SkillService (InMemory)**: inserção/atualização com capacidades (ordem, `Trim`); `null` → listas vazias; 16 itens, item vazio, item de 151 caracteres → inválido sem gravar (POST e PUT); 15 itens de 150 caracteres aceitos; `Update` inexistente → não encontrado; leitura com `projects` (uso preenchido e `null`, ordem por id, sem skills aninhadas); skill sem vínculos → `projects` vazio.
- **Uso (InMemory)**: grava; apaga idioma com vazio/`null`; 501 caracteres → inválido; `404` para projeto inexistente, skill inexistente e sem vínculo; `PUT /projects` com `skillIds` reduzido preserva o uso mantido e remove o vínculo retirado.
- **Endpoints (`WebApplicationFactory`)**: critério 1 (`GET /skills/{id}` em JSON, sem `skills` aninhado); `GET /skills` com listas vazias; `PUT /skills` inválido → `400` com `message`; rota de uso `200`/`400`/`404`; `PUT /projects` preservando uso; rota de uso sem HMAC → `401`; `GET /projects` sem campos novos nas skills.
- **Migration**: operações de `Up` (4 colunas, nenhuma operação de tabela/FK/PK) e `Down` (4 drops); snapshot coerente (`HasPendingModelChanges`) e nova migration é a última; teste em PostgreSQL (`APIPROJETOS_TEST_POSTGRES`): aplica até 001, insere projetos/skills/vínculos, aplica `Up`, confere vínculos, listas vazias e uso `null`, reverte e confere vínculos.

## Impacto no contrato e no `my-website`

Leitura de `/skills`: só adiciona campos (`capabilities`, `capabilitiesBr`, `projects`) — compatível. Escrita de skills: campos opcionais novos (ausentes = listas vazias). Nova rota de escrita protegida por HMAC. Leitura de `/projects` inalterada. Consumidor: `my-website/.specs/014-skills-list-detail.md`.

## Riscos e dúvidas

- Sem SDK .NET no ambiente: build, testes e geração da migration não foram executados; o dono roda o QA localmente (ver ADR 0002).
- O formato exato do snapshot para `text[]` pode diferir do gerado pelo EF; o teste `HasPendingModelChanges` aponta qualquer divergência.
- `PUT /skills` sem `capabilities` apaga as capacidades (semântica de substituição já usada nos demais campos do `PUT`).
