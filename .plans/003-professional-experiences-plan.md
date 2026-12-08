# Plano — 003 Experiência profissional: experiências, atividades e skills

> Spec: `.specs/003-professional-experiences.md`
> Status: done (pendente de QA local em PostgreSQL e Docker)
> Data: 2026-11-30

## Objetivo

Expor experiências profissionais (bilíngues) com atividades ordenadas e skills vinculadas em `GET/POST/PUT/DELETE /experiences`, com migration que só cria três tabelas, contrato em `.docs` e Swagger. Consumidor: `my-website/.specs/017-about-me-experience-api.md`.

## Critérios de aceitação

Os 10 da seção 14 da spec (C1–C10, na ordem):

| # | Critério | Teste principal |
|---|---|---|
| C1 | `GET /{id}` e `GET` lista (atividades e skills na ordem, `endDate` nulo, lista vazia) | Service + Endpoint |
| C2 | `POST` válido: `201`, `Location`, datas normalizadas, `skillId` 999 ignorado | Service + Endpoint |
| C3 | Opcionais nulos aceitos; obrigatórios ausentes → `400` | Service |
| C4 | `400` para datas, textos longos, atividade 501, 16 atividades; nada gravado | Service (+ Endpoint) |
| C5 | `PUT`: substitui, omitido mantém, `[]` limpa; reordenar skills | Service |
| C6 | `404` em `GET/PUT/DELETE` de id inexistente | Service + Endpoint |
| C7 | `DELETE` remove atividades e vínculos; excluir skill remove só o vínculo | Service (InMemory) + `[PostgresFact]` (FK real) |
| C8 | Períodos sobrepostos e mesma empresa aceitos | Service |
| C9 | Migration `Up`/`Down`; `/projects` e `/skills` inalterados; `401`/`403` nas rotas novas | Migration + Endpoint |
| C10 | `ARCHITECTURE.md`, `BUSINESS.md` e Swagger atualizados | Revisão + Swagger |

## Decisões de desenho

- **Entidades**: `Experience` (`Id`, `Company`, `CompanyBr`, `Role`, `RoleBr`, `Location`, `LocationBr`, `StartDate` não nulo, `EndDate` nulo, coleções `Activities` e `ExperienceSkills`); `ExperienceActivity` (`Id`, `ExperienceId`, `Position`, `Description`, `DescriptionBr`); `ExperienceSkill` (junção explícita, chave composta `ExperienceId`+`SkillId`, `Position`, navegação `Skill`). `Skill` **não** ganha coleção nova (`HasOne(es => es.Skill).WithMany()`): `/skills` e seus DTOs não mudam.
- **Ordem** guardada em `Position` (sem índice único, para não criar conflito ao substituir a lista); leitura ordena por `Position`, lista por `Id`.
- **Cascatas**: excluir experiência remove atividades e vínculos; excluir skill remove só os vínculos.
- **Escrita**: `ExperienceService` valida **tudo antes de tocar o DbContext** (aparar espaços, obrigatórios, 150/500/15, datas com `TimeProvider`), inclusive antes do `404` do `PUT` (como `ProjectService`). `ExperienceWriteResult` no mesmo formato de `ProjectWriteResult` (WET aceito). Auxiliares de data (`TryParseMonth`, mês atual) duplicados uma vez em vez de refatorar `ProjectService`.
- **`skillIds`**: ids distintos na ordem da primeira ocorrência; só os existentes entram; inexistentes ignorados em silêncio (decisão do dono).
- **`PUT`**: `activities`/`skillIds` ausentes ou `null` mantêm; `[]` remove. Atividades têm id próprio (apaga e recria). Skills são **reconciliadas** (atualiza `Position` dos mantidos, remove os retirados, adiciona os novos) para evitar conflito de rastreamento ao reordenar.
- **Leitura**: `ExperienceOutputDto` com `SkillOutputDto` existente; `Include`/`ThenInclude` com `AsNoTracking` (número fixo de consultas).
- **Migration**: gerada com `dotnet ef migrations add AddProfessionalExperiences`; só `CreateTable`/`CreateIndex`; `Down` descarta as três tabelas.
- **Fora**: seed do conteúdo (não está na spec; oferecido como follow-up), mudanças em `SkillService`.

## Passos

- [x] 1. Testes em vermelho: `ExperienceServiceTests`, `ExperienceEndpointsTests`, `AddProfessionalExperiencesMigrationTests`.
- [x] 2. Entidades + `DbSet`/mapeamento em `PostgreDBSettings`.
- [x] 3. Migration e snapshot; mover a asserção "é a última migration" para o novo teste de migration.
- [x] 4. DTOs (`ExperienceInputDto`, `ExperienceActivityDto`, `ExperienceOutputDto`), `ExperienceWriteResult`.
- [x] 5. `ExperienceService` (leitura, escrita, validação, exclusão).
- [x] 6. `ExperienceController` com Swagger e mensagens em português; `AddScoped<ExperienceService>`.
- [x] 7. Docs: `ARCHITECTURE.md`, `BUSINESS.md`; ADR `adrs/0003-professional-experiences.md`; status da spec e do mapa.
- [~] 8. QA: `dotnet build` e `dotnet test` verdes (148 aprovados, 4 ignorados); `dotnet format` sem alterações nos arquivos novos; **pendentes**: `docker build` (daemon parado) e os 4 `[PostgresFact]` (sem PostgreSQL acessível).

## Arquivos

| Ação | Arquivo |
|---|---|
| Criar | `ApiProjetos/Domains/Entities/Experience.cs`, `ExperienceActivity.cs`, `ExperienceSkill.cs` |
| Alterar | `ApiProjetos/Models/PostgreDBSettings.cs`, `ApiProjetos/Program.cs` |
| Criar | `ApiProjetos/Migrations/<ts>_AddProfessionalExperiences.cs` (+ Designer); alterar `PostgreDBSettingsModelSnapshot.cs` |
| Criar | `ApiProjetos/Services/Experiences/*` (service, DTOs, result), `ApiProjetos/Controllers/ExperienceController.cs` |
| Criar | `ApiProjetos.Tests/Services/ExperienceServiceTests.cs`, `Endpoints/ExperienceEndpointsTests.cs`, `Migrations/AddProfessionalExperiencesMigrationTests.cs` |
| Alterar | `ApiProjetos.Tests/Migrations/AddSkillCapabilitiesAndProjectSkillUsageMigrationTests.cs` (deixa de ser a última migration) |
| Alterar | `.docs/ARCHITECTURE.md`, `.docs/BUSINESS.md`, `.specs/003-…`, `my-website/.plans/000-portfolio-breakdown.md` |
| Criar | `adrs/0003-professional-experiences.md` |

## Testes

- **Service (InMemory)**: leitura na ordem e lista vazia; `POST` com normalização de datas, `Trim`, opcionais nulos, id repetido e inexistente; cada `400` (nada gravado, inclusive atividades); `PUT` com substituição, omitido, `[]` e reordenação de skills; `404`; `DELETE` com atividades e vínculos; sobreposição e mesma empresa.
- **Endpoints (`WebApplicationFactory`)**: JSON camelCase sem `capabilities`/`projects` nas skills; `201` com `Location`; `400` com `message`; `404`; `401`/`403` nas rotas novas; `GET /projects` e `GET /skills` sem campos novos.
- **Migration**: operações de `Up`/`Down`; snapshot coerente e nova migration é a última; `[PostgresFact]` aplica até 002 com dados, aplica `Up`, reverte e confere `Projects`/`Skills`/`ProjectSkill` idênticos; `[PostgresFact]` da exclusão de skill com FK real.

## Impacto no contrato e no `my-website`

Só adiciona rotas e tabelas (compatível). Consumidor: spec 017. Ids estáveis.

## Riscos

- `dotnet-ef` 8.0.10 contra EF 9.0.6: se a geração falhar, escrever a migration à mão (como na 002); o teste `HasPendingModelChanges` valida.
- InMemory não aplica FK em cascata do banco: o critério de exclusão de skill é provado em PostgreSQL real.
- Sem commit nem push: o dono decide (branch atual `main`).
