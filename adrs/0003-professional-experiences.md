# 0003 — Experiência profissional: experiências, atividades e skills

- Data: 2026-11-30
- Status: Aceito

## Contexto

A spec `003-professional-experiences` (consumidor: `my-website/.specs/017-about-me-experience-api.md`) move a experiência profissional da página Sobre mim, até então fixa no código do frontend, para a API: experiências com cargo, empresa, local e período bilíngues, atividades ordenadas e skills vinculadas, no padrão de `/projects`. Restrições: migration que só cria tabelas (sem tocar em `Projects`, `Skills` e `ProjectSkill`), reversível; `/skills` e `/projects` inalterados; leitura com número fixo de consultas; padrão Controller → Service → DbContext.

## Decisão

1. **Três tabelas**: `Experiences`, `ExperienceActivities` (filha, com id próprio) e `ExperienceSkills` (junção explícita com chave composta `ExperienceId`+`SkillId`). Colunas de texto como `text`; os limites (150, 500 e 15 atividades) são validados no service, como na spec 002.
2. **Ordem em `Position`**: atividades e skills guardam a posição enviada. Sem índice único em `Position`, para que substituir a lista não dependa da ordem de apagar e inserir. A leitura ordena por `Position`; a lista de experiências, por `Id`.
3. **`Skill` não muda**: a junção usa `HasOne(es => es.Skill).WithMany()`, sem coleção em `Skill`. Assim `/skills` e seus DTOs permanecem idênticos (há um teste que confere as propriedades).
4. **Cascatas**: excluir a experiência remove atividades e vínculos; excluir uma skill remove só os vínculos (a experiência permanece).
5. **Escrita**: `ExperienceService` valida tudo antes de tocar o `DbContext` (inclusive antes do `404` do `PUT`, como `ProjectService`), de modo que um `400` não grava nada. `ExperienceWriteResult` repete o formato de `ProjectWriteResult` (WET). Os auxiliares de data foram duplicados uma vez em vez de refatorar `ProjectService`.
6. **Semântica do `PUT`**: `activities` e `skillIds` ausentes ou `null` mantêm o gravado; `[]` remove. As atividades são removidas e recriadas. As skills são **reconciliadas** (atualiza `Position` dos mantidos, remove os retirados, adiciona os novos), porque recriar um vínculo com a mesma chave composta no mesmo contexto gera conflito de rastreamento ao apenas reordenar.
7. **`skillIds` inexistentes são ignorados em silêncio** (decisão do dono, igual a `/projects`); repetidos valem uma vez.
8. **Leitura**: `Include`/`ThenInclude` com `AsNoTracking` e `AsSplitQuery` (3 consultas fixas, sem produto cartesiano entre atividades e skills). Skills no formato de `Project.skills` (`SkillOutputDto`).
9. **Migration gerada pela ferramenta** (`dotnet ef`): só `CreateTable`/`CreateIndex`; o `Down` descarta as três tabelas.
10. **Conteúdo inicial por script SQL, fora da spec**: `scripts/seed/003-professional-experiences.sql`, pedido depois pelo dono, gerado do `about-me.json`. Idempotente (identifica a experiência por empresa, cargo e início; substitui atividades e vínculos), resolve skills por nome com os aliases do seed 002 e não cria skills. Não foi executado contra um PostgreSQL neste ambiente.

## Alternativas consideradas

- **Skills como lista de texto na experiência** (como o frontend tinha): mais simples, mas perde o vínculo com `Skills` pedido pelo dono.
- **Many-to-many por navegação de salto** (como `Project.Skills`): não guarda a ordem das skills da experiência, que o frontend precisa preservar.
- **Rotas próprias para atividades e vínculos**: mais superfície de API sem ganho; a spec define escrita em `POST`/`PUT /experiences`.
- **`400` para `skillId` inexistente**: evita vínculo perdido sem aviso, mas diverge de `/projects`; o dono escolheu consistência.
- **Índice único em `Position`**: garantiria posições sem repetição, ao custo de conflitos ao substituir listas.
- **`Skill.ExperienceSkills`**: alteraria o modelo de `Skill` sem necessidade.

## Consequências

- Só rotas e tabelas novas: o site atual continua funcionando e `/projects`/`/skills` não mudam.
- Ids de skill errados no cadastro passam despercebidos: conferir a leitura de cada experiência após cadastrar.
- `Down` descarta o conteúdo cadastrado: exportar via `GET /experiences` antes de reverter.
- Tecnologias sem skill (SignalR, Jira, WordPress, Kajabi, Google Analytics, Java, PL/SQL) ficam sem tag até serem cadastradas como skill; depois, basta um `PUT /experiences/{id}` com os novos `skillIds`.
- **Não verificado neste ambiente**: o servidor PostgreSQL não estava acessível aos testes e o daemon do Docker estava parado. Os dois `[PostgresFact]` novos (migration `Up`/`Down` com dados e cascatas com FK real) e o `docker build` precisam ser executados pelo dono. O SQL da migration foi inspecionado via `dotnet ef migrations script` (FKs `ON DELETE CASCADE` conforme a decisão 4). O número fixo de consultas é garantido por desenho (`AsSplitQuery`), sem teste automatizado.
- Para quem não roda `dotnet ef`, `scripts/manual/apply-20261130-migrations.sql` aplica a mesma migration de forma idempotente (derivado do `dotnet ef migrations script`; não executado contra um PostgreSQL neste ambiente).
- Próximos passos: aplicar a migration pela conexão direta (porta 5432), cadastrar as 5 experiências (conteúdo de `my-website/.plans/content/about-me.json`) e publicar o frontend (`017`).
