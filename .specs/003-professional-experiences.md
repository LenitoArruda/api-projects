# Experiência profissional — experiências, atividades e skills — Spec

> **Status:** done (pendente de QA local em PostgreSQL e Docker)
> **Atualizado em:** 2026-11-30
> **Autor:** Lenito Arruda
> **Plano:** `.plans/003-professional-experiences-plan.md`
> **Consumidor:** `my-website/.specs/017-about-me-experience-api.md`
> **Depende de:** `002-skill-capabilities-project-usage` (as skills vinculadas já existem na API)
> **Épico:** `my-website/.plans/000-portfolio-breakdown.md`

## 1. Contexto e problema

A seção "Experiência" da página Sobre mim (`my-website`) é um conteúdo fixo no código do frontend: trocar um cargo, uma atividade ou uma tecnologia exige alterar o código e publicar o site. Projetos e skills já vêm da API; a experiência profissional é o único conteúdo do currículo que ainda não tem tabela nem rota na `api-projects`.

Esta spec **amplia o domínio da API**: `.docs/BUSINESS.md` hoje afirma que "Sobre mim" não faz parte da API e lista apenas Skills e Projects. Só a experiência profissional passa a ser da API; formação, certificados, idiomas e título do perfil continuam no frontend.

## 2. Usuários e jobs

- **Frontend `my-website`**: ler as experiências, com atividades e skills, nos dois idiomas, em uma chamada.
- **Dono**: cadastrar, editar e excluir experiências, atividades e skills de cada experiência (escrita administrativa), como já faz com projetos.

## 3. Resultado esperado

A API expõe experiências profissionais com texto bilíngue, atividades ordenadas e skills vinculadas, com o mesmo padrão de leitura e escrita de `/projects`. O frontend deixa de carregar o texto das experiências.

## 4. Métricas de sucesso

Não aplicável.

## 5. Escopo

### Dentro

- Tabela de **experiências**, tabela de **atividades da experiência** e tabela de **vínculo experiência–skill**.
- Rotas `GET /experiences`, `GET /experiences/{id}`, `POST /experiences`, `PUT /experiences/{id}` e `DELETE /experiences/{id}`.
- Migration que só cria as três tabelas, sem alterar `Projects`, `Skills` nem `ProjectSkill`; reversível.
- Contrato atualizado em `.docs/ARCHITECTURE.md` (tabelas, rotas, modelos), `.docs/BUSINESS.md` (domínio Experiências) e no Swagger.

### Fora

- Formação e certificados; idiomas falados e título do perfil (continuam no frontend).
- Texto de uso da skill por experiência (como o `usage` de projeto).
- Alterar a leitura de `/skills` e `/projects` (a skill não ganha lista de experiências).
- Rotas próprias para atividades e para o vínculo skill: tudo é gravado em `POST`/`PUT /experiences`.
- Ordenação e filtros no servidor; autenticação das rotas de escrita (item já aberto no épico).

## 6. Fluxos

### Fluxo principal

1. O dono cria a experiência em `POST /experiences` com os dados, as atividades e os `skillIds`.
2. O frontend lê `GET /experiences` com atividades e skills, uma chamada para a seção inteira.
3. O dono ajusta com `PUT /experiences/{id}` ou remove com `DELETE /experiences/{id}`.

### Fluxos alternativos e de exceção

- Requisição inválida → `400` com `{ "message": "…" }` em português, sem gravar nada (nem atividades nem vínculos parciais).
- Experiência inexistente em `GET /{id}`, `PUT` ou `DELETE` → `404` com `{ "message": "…" }`.
- Sem experiências cadastradas → `GET /experiences` retorna `200` com lista vazia.
- Excluir uma skill vinculada a experiências remove apenas o vínculo; a experiência continua existindo.

## 7. Regras e casos de borda

- **Campos de texto** (espaços das pontas removidos; vazio em campo opcional grava `null`):

| Campo | Regra |
|---|---|
| `company` | Obrigatório, até 150 caracteres (inglês; nome oficial) |
| `companyBr` | Opcional, até 150; `null` = o nome é o mesmo nos dois idiomas |
| `role` / `roleBr` | Obrigatórios, até 150 cada |
| `location` / `locationBr` | Opcionais, até 150 cada |

- **Datas**: mesmas regras de `/projects`. `startDate` obrigatório (`YYYY-MM-DD`; dia normalizado para `01`; não posterior ao mês atual, em UTC). `endDate` opcional (`null`/ausente = atual); dia normalizado para `01`; não posterior ao mês atual nem anterior a `startDate` (mesmo mês é permitido).
- **Atividades** (`activities`): até 15 por experiência; cada uma exige `description` (inglês) e `descriptionBr` (português), não vazios e com até 500 caracteres cada. A ordem enviada é a ordem retornada. Atividades não têm identificador público: a lista é sempre substituída por inteiro.
- **Skills** (`skillIds`): ordem enviada = ordem retornada; ids repetidos valem uma vez (fica a primeira ocorrência); `skillId` que não existe é ignorado em silêncio, como em `/projects` (os demais são vinculados e a resposta é de sucesso).
- **`PUT`**: exige os mesmos campos obrigatórios do `POST` (substitui os campos); `activities` e `skillIds` ausentes ou `null` mantêm o que está gravado; `[]` remove todos.
- **`POST`**: `activities` e `skillIds` ausentes = listas vazias.
- Vários cargos na mesma empresa são experiências separadas; períodos que se sobrepõem são válidos (ex.: voluntariado durante um emprego, freelancer em paralelo).
- Ids são estáveis e não reaproveitados (regra 4 de `.docs/BUSINESS.md`).
- A ordem de `GET /experiences` é por `id` e não depende das datas (o cliente ordena).

## 8. Dados e contratos

**Experience** — leitura (`GET /experiences`, `GET /experiences/{id}`; JSON em camelCase):

| Campo | Tipo | Observação |
|---|---|---|
| `id` | int | Somente leitura |
| `company` / `companyBr` | string / string ou `null` | Empresa (inglês / português) |
| `role` / `roleBr` | string | Cargo (inglês / português) |
| `location` / `locationBr` | string ou `null` | Local ou modalidade |
| `startDate` | string `YYYY-MM-DD` | Início (dia sempre `01`) |
| `endDate` | string `YYYY-MM-DD` ou `null` | Fim (dia sempre `01`); `null` = cargo atual |
| `activities` | `{ description, descriptionBr }[]` | O que foi feito, na ordem cadastrada; lista vazia (nunca `null`) |
| `skills` | `Skill[]` | Mesmo formato de `Project.skills` (sem `capabilities`, `capabilitiesBr` e `projects`), na ordem cadastrada; lista vazia (nunca `null`) |

**Experience** — escrita (`POST`/`PUT`): os mesmos campos, sem `id`, trocando `skills` por `skillIds: int[]`. `POST` → `201` com `{ "id": n }` e header `Location`; `PUT`/`DELETE` → `200` com `{ "success": true }`.

Migration: cria as tabelas de experiências, de atividades da experiência e do vínculo experiência–skill; exclusão de uma experiência remove suas atividades e vínculos; exclusão de uma skill remove só os vínculos dela. O `Down` descarta as três tabelas e o conteúdo cadastrado.

## 9. Permissões e segurança

Todas as rotas passam pelo middleware HMAC (`401`/`403` como nas demais). Conteúdo público do site: nenhum dado pessoal sensível (telefone, endereço) é aceito ou documentado como campo. Mensagens de erro sem detalhes internos.

## 10. Requisitos não funcionais

- `GET /experiences` com número fixo de consultas ao banco, independentemente da quantidade de experiências, atividades ou skills.
- Compatível com o site atual: apenas rotas novas; as respostas de `/projects` e `/skills` não mudam.
- Textos de erro em português; documentação das rotas no Swagger (ambiente `Development`).

## 11. Dependências e riscos

| Dependência / risco | Impacto | Mitigação | Dono |
|---|---|---|---|
| Conteúdo das 5 experiências atuais (`my-website/.plans/content/about-me.json`) | Seção vazia no frontend | Cadastrar antes de publicar o `017` | Lenito |
| Tecnologias das experiências que não existem em `Skills` (SignalR, Jira, WordPress, Kajabi, Google Analytics, Java e PL/SQL) | Experiências cadastradas sem essas tags por enquanto | Cadastrar como skill no futuro (com nível e anos reais) e vincular com `PUT /experiences/{id}` | Lenito |
| Ids de skill inexistentes são ignorados em silêncio | Um id errado no cadastro some sem aviso | Conferir a leitura de cada experiência após cadastrar | Lenito |
| PDFs do currículo são arquivos estáticos | Página e PDF divergem após editar uma experiência | Atualizar os PDFs na mesma entrega de qualquer edição de conteúdo | Lenito |
| `Down` da migration descarta o conteúdo | Perda dos textos cadastrados no rollback | `about-me.json` permanece como cópia do conteúdo inicial; exportar via `GET` antes de reverter | Quem implementa |

## 12. Rollout e migração

1. Publicar a API com a migration (pela conexão direta, porta 5432). 2. Cadastrar as experiências atuais (PT/EN), com atividades e as skills que já existem (as tecnologias sem skill ficam de fora por enquanto). 3. Publicar o frontend (`017`). Rollback: reverter a migration e republicar; o site atual não depende das rotas novas (mas o `017` depende; revertê-lo primeiro).

## 13. Estratégia de teste

xUnit, no padrão dos testes existentes: serviço (leitura com atividades e skills na ordem; escrita válida; cada `400`; `PUT` com lista omitida, substituída e vazia; exclusão e exclusão de skill vinculada); endpoints com `WebApplicationFactory` (status, corpo, `401`/`403`, Swagger); migration `Up`/`Down` em banco PostgreSQL de teste com dados existentes; teste de número fixo de consultas. Dados de teste: as 5 experiências do `about-me.json` (inclui sobreposição de períodos e empresa sem tradução).

## 14. Critérios de aceite

- [ ] Dada uma experiência "Software Engineer" de ago. 2023 sem fim, com atividades A e B e skills React e Node.js (nessa ordem), quando `GET /experiences/{id}` é chamado, então retorna `"endDate": null`, as atividades A e B com `description` e `descriptionBr` na ordem e as skills React e Node.js na ordem, sem `capabilities` nem `projects`; e `GET /experiences` retorna todas por `id`, ou `200` com lista vazia se não houver nenhuma.
- [ ] Dado um `POST` com `startDate` "2023-06-15", `endDate` "2024-01-20", 2 atividades e `skillIds` [1, 2, 999] (999 não existe), quando processado, então retorna `201` com `{ "id": n }` e `Location`, e a leitura mostra "2023-06-01", "2024-01-01" e só as skills 1 e 2.
- [ ] Dado um `POST` sem `companyBr`, `location` e `locationBr`, quando processado, então retorna `201` e a leitura traz `null` nesses campos; sem `company`, `role`, `roleBr` ou com atividade sem `description`/`descriptionBr`, retorna `400`.
- [ ] Dado `startDate` ausente, em formato inválido ou futuro, `endDate` anterior ao início ou futuro, texto de 151 caracteres, atividade de 501 caracteres ou 16 atividades, quando processado, então retorna `400` com mensagem em português e nada é gravado (nem atividades nem vínculos).
- [ ] Dada uma experiência com atividades [A, B] e skills [React, Node.js], quando `PUT` envia atividades [C] e `skillIds` [Node.js, React], então a leitura mostra [C] e as skills nessa ordem; um `PUT` sem `activities` e `skillIds` mantém os dois; com `[]`, remove todos.
- [ ] Dado um `id` inexistente, quando `GET /{id}`, `PUT` ou `DELETE` é chamado, então retorna `404` e nada é criado ou alterado.
- [ ] Dada uma experiência com atividades e skills, quando `DELETE` é chamado, então ela, suas atividades e seus vínculos somem e as skills continuam em `GET /skills`; e dada uma skill vinculada a uma experiência, quando a skill é excluída, então a experiência continua existindo sem ela.
- [ ] Dadas duas experiências com períodos que se sobrepõem (ex.: jun. 2023–jan. 2024 e jan. 2021–jan. 2024) e dois cargos da mesma empresa, quando cadastradas, então ambas são aceitas.
- [ ] Dado o banco com projetos, skills e vínculos, quando a migration é aplicada e depois revertida, então `Projects`, `Skills` e `ProjectSkill` permanecem idênticos e as tabelas novas deixam de existir; as respostas de `/projects` e `/skills` não mudam; as rotas novas retornam `401` sem headers e `403` com API key desconhecida.
- [ ] Dados `.docs/ARCHITECTURE.md`, `.docs/BUSINESS.md` e o Swagger, quando consultados, então descrevem as três tabelas, as rotas, os modelos e as regras acima, sem a afirmação de que "Sobre mim" está fora da API para a experiência.

## 15. Decisões e questões abertas

| Tema | Decisão ou pergunta | Impacto | Dono | Status |
|---|---|---|---|---|
| Modelo | Três tabelas: experiências, atividades da experiência e vínculo experiência–skill | Pedido original do dono | Lenito | decidida |
| Escrita | Atividades e `skillIds` dentro de `POST`/`PUT /experiences`, sem rotas próprias | Segue o padrão de `/projects` | Lenito | decidida |
| Bilíngue | `company`/`companyBr` com `companyBr` opcional; cargo e atividades sempre nos dois idiomas | Reflete o conteúdo real (3 de 5 empresas têm o mesmo nome nos dois idiomas) | Lenito | decidida |
| Limites | 150 caracteres nos textos curtos, 500 por atividade, até 15 atividades | Espelha os limites da spec 002; maior atividade atual tem cerca de 190 caracteres | Lenito | decidida (2026-11-30) |
| Skill inexistente | `skillId` inexistente é ignorado em silêncio, igual a `/projects` | Consistência com `/projects`; risco de id errado passar despercebido (ver seção 11) | Lenito | decidida (2026-11-30) |
| Tecnologias sem skill | SignalR, Jira, WordPress, Kajabi, Google Analytics, Java e PL/SQL ficam sem skill por enquanto; serão cadastradas no futuro | Experiências sem essas tags até lá; `/skills` não muda agora | Lenito | decidida (2026-11-30) |
| Segurança | Endurecer a autenticação das rotas de escrita | Já aberto no épico | Lenito | aberta (fora desta spec) |
| Fonte do conteúdo | Após o cadastro, a API é a fonte; `about-me.json` vira cópia histórica da experiência | Evita duas fontes divergentes | Lenito | decidida |
