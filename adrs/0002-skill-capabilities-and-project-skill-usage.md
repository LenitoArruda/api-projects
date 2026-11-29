# 0002 — Capacidades de skills e uso da skill por projeto

- Data: 2026-11-29
- Status: Aceito

## Contexto

A spec `002-skill-capabilities-project-usage` (consumidor: `my-website/.specs/014-skills-list-detail.md`) pede, para cada skill, capacidades bilíngues e a lista de projetos em que foi aplicada, com o papel da skill em cada projeto. O vínculo skill–projeto era uma junção implícita do EF Core (tabela `ProjectSkill`, colunas `ProjectsId`/`SkillsId`) sem dados próprios, e `GET /skills` não trazia projetos. Restrições: preservar todos os vínculos existentes, migration reversível, `GET /skills` com número fixo de consultas, leitura de `/projects` inalterada, padrão Controller → Service → DbContext.

## Decisão

1. **Junção explícita sobre a tabela existente**: nova entidade `ProjectSkill` configurada com `UsingEntity<ProjectSkill>` na mesma tabela `ProjectSkill`. As propriedades `ProjectId`/`SkillId` são mapeadas para as colunas atuais `ProjectsId`/`SkillsId` (`HasColumnName`), o que mantém os nomes da PK (`PK_ProjectSkill`), das FKs (`FK_ProjectSkill_Projects_ProjectsId`, `FK_ProjectSkill_Skills_SkillsId`) e do índice (`IX_ProjectSkill_SkillsId`). A migration `20261129130000_AddSkillCapabilitiesAndProjectSkillUsage` só adiciona colunas; o `Down` só as remove. Os vínculos nunca são copiados nem recriados.
2. **Navegações de salto mantidas**: `Project.Skills` e `Skill.Projects` continuam existindo, então `PUT /projects` (`skillIds`) e a leitura de `/projects` não mudaram. Ao substituir `skillIds`, o EF remove só as linhas das skills retiradas; as linhas mantidas (com o uso) ficam intactas. `Skill.ProjectSkills` foi adicionada para a leitura com uso.
3. **Capacidades como `text[]`**: `List<string>` na entidade, array nativo do PostgreSQL via Npgsql; `NOT NULL` com default `ARRAY[]::text[]` na migration (skills existentes ficam com listas vazias). O array preserva a ordem e evita tabela extra.
4. **Uso no vínculo**: `Usage`/`UsageBr` (`text`, nulos) em `ProjectSkill`, escritos só pela rota `PUT /projects/{projectId}/skills/{skillId}/usage` (em `ProjectController`/`ProjectService`). Semântica de substituição: os dois campos são gravados a cada chamada; vazio, `null` ou ausente grava `null` (apaga aquele idioma). A validação (500 caracteres após `Trim`) ocorre antes da busca; um único `FindAsync` na chave composta cobre os três `404` (projeto, skill, sem vínculo), com uma única mensagem.
5. **Validação no service com resultado tipado**: `SkillWriteResult` (mesmo formato de `ProjectWriteResult`; duplicação única aceita pela regra WET de `DEVELOPMENT.md`) para `POST`/`PUT /skills`; a rota de uso reutiliza `ProjectWriteResult`. Limites: 15 itens por idioma, 150 caracteres por item, sem itens vazios (itens são aparados). O `SkillController` passou a seguir o `ProjectController`: sem `try/catch` que devolvia `ex.Message` ao cliente.
6. **Leitura**: `SkillWithProjectsOutputDto` (herda de `SkillOutputDto`) em `GET /skills` e `GET /skills/{id}`, com `projects` (`SkillProjectOutputDto`: dados do projeto + uso, sem skills aninhadas) ordenado por id do projeto. `SkillOutputDto` permanece igual dentro de `ProjectOutputDto`. Consulta única com `AsNoTracking().Include(ProjectSkills).ThenInclude(Project)`.
7. **Conteúdo inicial por script SQL**: `scripts/seed/002-skill-capabilities.sql`, em transação, atualiza capacidades por nome (`lower(btrim(Name))`) com aliases documentados; ignora skills ausentes; idempotente. Sem `usage` (não há texto de uso por projeto). Validado em PostgreSQL 16 local (DDL equivalente da migration + duas execuções do seed).

## Alternativas consideradas

- **Nova tabela de junção com cópia dos dados** (ou renomear colunas para `ProjectId`/`SkillId`): mais operações e risco de perder vínculos; nenhum ganho funcional.
- **Remover as navegações de salto e trabalhar só com `ProjectSkill`**: exigiria reescrever `ProjectInputDto`, `ProjectService` e `ProjectOutputDto`, fora do escopo.
- **Capacidades em `jsonb` ou tabela `SkillCapabilities`**: `jsonb` não traz vantagem para uma lista simples de strings; tabela própria adicionaria entidade, joins e ordenação explícita.
- **Uso dentro de `PUT /projects`**: quebraria o corpo atual da rota (decisão da spec: rota própria).
- **Atualização parcial do uso (campo ausente = manter)**: exigiria distinguir ausente de `null` no JSON; a spec define que `null` apaga.
- **`404` com mensagens distintas por caso**: exigiria duas consultas extras sem benefício para o dono.
- **Seed via migration (`InsertData`/SQL na migration)**: misturaria conteúdo com esquema e reaplicaria em ambientes de teste; o script é opcional e reexecutável.

## Consequências

- Leitura de `/skills` só ganha campos (compatível com o site atual); leitura de `/projects` inalterada.
- `PUT /skills` sem `capabilities` grava listas vazias (mesma semântica de substituição dos demais campos).
- Excluir projeto ou skill continua apagando os vínculos (cascade) e, com eles, o uso.
- Migration, Designer e snapshot foram escritos à mão (sem SDK .NET no ambiente). O dono deve rodar `dotnet build`, `dotnet test` (inclui `HasPendingModelChanges` e o mapeamento da junção) e, com `APIPROJETOS_TEST_POSTGRES`, o teste da migration com vínculos. Se o EF apontar diferenças no snapshot (por exemplo, o formato de `PrimitiveCollection` para `text[]`), corrigir o snapshot/Designer mantendo a migration só com `AddColumn`/`DropColumn`.
- Próximos passos: aplicar a migration, rodar o seed, cadastrar os usos por projeto quando houver texto e publicar o frontend (`014`).
