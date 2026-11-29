# Skills — capacidades e uso por projeto — Spec

> **Status:** done (pendente de QA local)
> **Atualizado em:** 2026-11-29
> **Autor:** Lenito Arruda
> **Plano:** `.plans/002-skill-capabilities-project-usage-plan.md`
> **Consumidor:** `my-website/.specs/014-skills-list-detail.md`
> **Depende de:** `001-project-timeline-ai-fields`
> **Épico:** `my-website/.plans/000-portfolio-breakdown.md`

## 1. Contexto e problema

A página de Skills vai mostrar, para cada skill, o que o dono sabe fazer com ela e os projetos em que foi aplicada, com o papel da skill em cada um. Hoje a skill só tem descrição, estrelas, anos e imagem; o vínculo skill–projeto é uma junção implícita sem dados (`ProjectSkill`); e `GET /skills` não retorna projetos.

## 2. Usuários e jobs

- **Frontend**: montar listagem, contagem de projetos, detalhe e cartões com uma chamada.
- **Dono**: cadastrar o conteúdo extraído do seu PDF.

## 3. Resultado esperado

Skills com capacidades bilíngues e projetos relacionados; vínculos com o texto bilíngue de uso.

## 4. Métricas de sucesso

Não aplicável.

## 5. Escopo

### Dentro

- `capabilities`/`capabilitiesBr` na skill (leitura e escrita).
- `usage`/`usageBr` no vínculo skill–projeto e rota de escrita própria.
- Lista `projects` na leitura de skills.
- Migration preservando vínculos; contrato e Swagger atualizados.

### Fora

- Categorias; filtros no servidor; uso na leitura de `/projects`; autenticação.

## 6. Fluxos

### Fluxo principal

1. O dono grava capacidades em `POST`/`PUT /skills` e o uso em `PUT /projects/{projectId}/skills/{skillId}/usage`.
2. O frontend lê `GET /skills` com capacidades e projetos.

### Fluxos alternativos e de exceção

- Rota de uso: projeto/skill inexistente ou não vinculados → `404`; texto acima do limite → `400`; texto vazio ou `null` apaga o uso daquele idioma.
- `PUT /projects/{id}` (`skillIds`) preserva o uso das skills mantidas e descarta o das removidas.

## 7. Regras e casos de borda

- Capacidades: até 15 itens por idioma, cada um com até 150 caracteres e não vazio; ordem preservada; listas vazias (nunca `null`) quando não cadastradas.
- Uso: até 500 caracteres por idioma.
- `projects` não inclui as skills de cada projeto (sem aninhamento cíclico).
- Leitura de `/projects` não muda.

## 8. Dados e contratos

Item de `projects` em cada skill: `id`, `name`, `shortDescription`, `shortDescriptionBr`, `startDate`, `endDate`, `aiUsage`, `usage`, `usageBr` (`null` quando não cadastrado).

Nova rota: `PUT /projects/{projectId}/skills/{skillId}/usage` — corpo `{ "usage": "…", "usageBr": "…" }` → `200 { "success": true }`.

Migration: converte a junção implícita em explícita preservando todos os vínculos; reversível (o `Down` descarta capacidades e usos).

## 9. Permissões e segurança

Nova rota protegida pelo middleware HMAC.

## 10. Requisitos não funcionais

`GET /skills` com número fixo de consultas, independentemente da quantidade de skills; compatível com o site atual.

## 11. Dependências e riscos

| Dependência / risco | Impacto | Mitigação | Dono |
|---|---|---|---|
| Spec `001` publicada | Campos de projeto ausentes | Publicar antes | Lenito |
| PDF com capacidades e usos | Conteúdo vazio | Cadastrar antes do frontend | Lenito |
| Conversão da junção perde vínculos | Projetos sem skills | Teste de migration com dados reais copiados | Quem implementa |

## 12. Rollout e migração

1. Publicar `001`. 2. Publicar esta spec. 3. Cadastrar o conteúdo do PDF (PT/EN). 4. Publicar o frontend (`014`). Rollback: reverter a migration.

## 13. Estratégia de teste

xUnit: leitura com capacidades e projetos; listas vazias; validações; rota de uso (sucesso, `404` nos três casos, `400`, apagar); preservação ao editar `skillIds`; migration com dados.

## 14. Critérios de aceite

- [ ] Dada uma skill com 3 capacidades por idioma vinculada a 2 projetos (um com uso), quando `GET /skills/{id}` é chamado, então traz as capacidades na ordem e `projects` com 2 itens (uso preenchido em um, `null` no outro), sem skills aninhadas.
- [ ] Dado `PUT /skills/{id}` com 16 capacidades, item vazio ou item de 151 caracteres, quando processado, então retorna `400` e nada é gravado.
- [ ] Dada React vinculada ao projeto 5, quando a rota de uso recebe textos válidos, então retorna `200` e a leitura mostra o uso; texto de 501 caracteres → `400`; sem vínculo → `404`.
- [ ] Dado um uso cadastrado, quando a rota recebe `usage` vazio, então o uso em inglês vira `null` e o português permanece.
- [ ] Dado o projeto 5 com React (com uso) e Node, quando `PUT /projects/5` envia só React, então React mantém o uso e Node é desvinculada.
- [ ] Dado o banco com vínculos, quando a migration é aplicada e revertida, então todos os vínculos continuam existindo.
- [ ] Dados `.docs/ARCHITECTURE.md` e o Swagger, quando consultados, então descrevem os campos novos, `projects` e a rota de uso; o site atual continua funcionando.

## 15. Decisões e questões abertas

| Tema | Decisão ou pergunta | Impacto | Dono | Status |
|---|---|---|---|---|
| Onde fica o uso | No vínculo skill–projeto | Descreve a relação | Lenito | decidida |
| Escrita do uso | Rota própria | Não quebra `PUT /projects` | Lenito | decidida |
| Leitura | `projects` embutido em skills | Uma chamada atende a página | Lenito | decidida |
| Limites | 15 capacidades, 150 caracteres cada, 500 por uso | Textos curtos | Lenito | decidida |
