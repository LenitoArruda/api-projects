# Projetos — datas e nível de uso de IA — Spec

> **Status:** done (pendente de QA local)
> **Atualizado em:** 2026-11-29
> **Autor:** Lenito Arruda
> **Plano:** `.plans/001-project-timeline-ai-fields-plan.md`
> **Consumidores:** `my-website/.specs/011-projects-list-detail.md`, `012-projects-ai-tag.md`, `013-projects-timeline.md`
> **Épico:** `my-website/.plans/000-portfolio-breakdown.md`

## 1. Contexto e problema

O site vai exibir os projetos em ordem cronológica e indicar, com transparência, o uso de IA em cada um. Hoje `Project` só tem `id`, nomes, descrições, URLs e skills; não há datas nem uso de IA, e o `id` (ordem de cadastro) não representa a cronologia.

## 2. Usuários e jobs

- **Frontend `my-website`**: ler datas e nível de IA.
- **Dono**: cadastrar e editar esses dados (escrita administrativa).

## 3. Resultado esperado

Cada projeto informa quando foi feito e qual foi o papel da IA.

## 4. Métricas de sucesso

Não aplicável.

## 5. Escopo

### Dentro

- Campos `startDate`, `endDate` e `aiUsage` em leitura (`GET /projects`, `GET /projects/{id}`) e escrita (`POST`, `PUT /projects/{id}`), com validação.
- Migration preservando os projetos existentes.
- Contrato atualizado em `.docs/ARCHITECTURE.md` e no Swagger.

### Fora

- Ordenação ou filtros no servidor; mudanças em `Skill`; autenticação.

## 6. Fluxos

### Fluxo principal

1. O frontend lê os projetos com os três campos.
2. O dono cria/edita projetos informando os campos.

### Fluxos alternativos e de exceção

- Requisição inválida → `400` com `{ "message": "…" }` em português, sem gravar.

## 7. Regras e casos de borda

- `startDate`: obrigatório na escrita; pode vir `null` na leitura só em projetos antigos não preenchidos.
- `endDate`: opcional; `null` = em andamento; não pode ser anterior a `startDate`.
- Datas com precisão de mês: o dia é normalizado para `01`; datas posteriores ao mês atual → `400`.
- `aiUsage`: obrigatório na escrita; `none`, `assisted` ou `generated`; aceito sem diferenciar maiúsculas e gravado em minúsculas; outro valor → `400`.
- A ordem da lista retornada não muda.

## 8. Dados e contratos

| Campo (JSON) | Tipo | Significado |
|---|---|---|
| `startDate` | `YYYY-MM-DD` ou `null` | Início (mês) |
| `endDate` | `YYYY-MM-DD` ou `null` | Fim (mês); `null` = em andamento |
| `aiUsage` | string | `none` (sem IA), `assisted` (dono desenvolveu com IA apoiando), `generated` (gerado majoritariamente por IA, com direção e revisão do dono) |

Projetos existentes após a migration: datas `null` e `aiUsage` = `none`, até o dono preencher. Migration reversível (o `Down` descarta os valores).

## 9. Permissões e segurança

Sem mudança: rotas protegidas pelo middleware HMAC; mensagens de erro sem detalhes internos.

## 10. Requisitos não funcionais

Compatível com o site atual (só adiciona campos); sem consultas extras ao banco.

## 11. Dependências e riscos

| Dependência / risco | Impacto | Mitigação | Dono |
|---|---|---|---|
| Datas e níveis reais de cada projeto | Linha do tempo e tags incorretas | Preencher antes de publicar o frontend | Lenito |
| `aiUsage` = `none` por padrão oculta IA em projetos antigos | Informação imprecisa | Preenchimento obrigatório antes do frontend | Lenito |

## 12. Rollout e migração

1. Publicar a API com a migration. 2. Dono preenche os campos de todos os projetos. 3. Publicar o frontend (`011`). Rollback: reverter a migration e republicar; o site atual não depende dos campos.

## 13. Estratégia de teste

xUnit: leitura com campos; criação válida; cada `400`; normalização do dia; projetos sem datas; `Up`/`Down` da migration em banco limpo.

## 14. Critérios de aceite

- [ ] Dado um projeto de mar. 2024 a jun. 2024 com `assisted`, quando `GET /projects/{id}` é chamado, então retorna `"startDate": "2024-03-01"`, `"endDate": "2024-06-01"` e `"aiUsage": "assisted"`; sem fim, `endDate` é `null`.
- [ ] Dado um `POST` com `startDate` "2024-03-15", sem `endDate` e `aiUsage` "Generated", quando processado, então retorna `201` e o projeto lido tem "2024-03-01", `null` e "generated".
- [ ] Dado `startDate` ausente, `endDate` antes do início, data futura ou `aiUsage` inválido, quando processado, então retorna `400` em português e nada é gravado.
- [ ] Dados projetos existentes, quando a migration é aplicada, então mantêm todos os campos atuais e ficam com datas `null` e `aiUsage` "none"; revertida, os três campos deixam de existir.
- [ ] Dada a versão atual do site, quando consome a API nova, então continua funcionando.
- [ ] Dados `.docs/ARCHITECTURE.md` e o Swagger, quando consultados, então descrevem os três campos e suas regras.

## 15. Decisões e questões abertas

| Tema | Decisão ou pergunta | Impacto | Dono | Status |
|---|---|---|---|---|
| Formato | `YYYY-MM-DD` com dia `01` | Precisão de mês | Lenito | decidida |
| `aiUsage` | String com 3 valores | Legível e extensível | Lenito | decidida |
| Dados antigos | Sem datas e `none` até o preenchimento | Não inventar dados | Lenito | decidida |
| Datas futuras | Rejeitadas | Em andamento usa `endDate` nulo | Lenito | decidida |
