# Arquitetura

## Visão geral

```
┌──────────────────────┐   HTTPS + headers HMAC   ┌──────────────────────┐        ┌──────────────────────┐
│  my-website (SPA)    │ ───────────────────────▶ │ api-projects (.NET)  │ ─────▶ │ PostgreSQL (Supabase)│
│  React + TypeScript  │   GET /skills, /projects │  Web API REST        │  EF    │                      │
└──────────────────────┘                          └──────────────────────┘  Core  └──────────────────────┘
```

## Repositórios

| Repositório | Papel |
|---|---|
| `api-projects` (este) | API REST de habilidades e projetos; único ponto de acesso ao banco |
| `my-website` | Cliente SPA (React) que consome esta API |

## Stack

| Tecnologia | Uso |
|---|---|
| .NET 8 (ASP.NET Core Web API, controllers) | API REST. O .NET 8 saiu de suporte em 10/11/2026: a próxima atualização de framework deve ser para o .NET 10 (LTS) |
| Entity Framework Core + Npgsql | ORM e migrations para PostgreSQL |
| xUnit | Testes unitários e de integração |
| Swagger (Swashbuckle) | Documentação interativa, apenas em `Development` |
| Docker | Empacotamento da API para hospedagem |
| `dotnet format` | Formatação e análise de estilo |

## Banco de dados

PostgreSQL hospedado no Supabase. Esquema versionado exclusivamente por migrations do EF Core.

| Tabela | Descrição |
|---|---|
| `Skills` | Habilidades |
| `Projects` | Projetos |
| `ProjectSkill` | Junção muitos-para-muitos entre projetos e habilidades (`ProjectsId`, `SkillsId`), mapeada pela entidade `ProjectSkill`; guarda o uso da skill no projeto (`Usage`, `UsageBr`) |
| `LoginAttempts` | Tentativas de login do administrador (`OriginHash`, `AttemptedAt`): estado compartilhado do limite de tentativas; só guarda os últimos 15 minutos (podada a cada login) |
| `Experiences` | Experiências profissionais (empresa, cargo, local, período; textos em inglês e português) |
| `ExperienceActivities` | Atividades de cada experiência (`Description`, `DescriptionBr`, `Position`); excluídas junto com a experiência |
| `ExperienceSkills` | Vínculo experiência–habilidade (`ExperienceId`, `SkillId`, `Position`); excluir a experiência ou a habilidade remove só o vínculo |

## Hospedagem

| Peça | Onde | Observação |
|---|---|---|
| API | **Vercel**, Container Runtime (Docker) | A Vercel não tem runtime .NET nativo; ela constrói o `Dockerfile` da raiz e executa a API como Vercel Function, escalando a zero quando ociosa |
| Banco | **Supabase** (PostgreSQL gerenciado) | Conexão pelo pooler (Supavisor) |
| Frontend | Vercel | Projeto separado (`my-website`) |

### Requisitos da API para rodar na Vercel

1. **`Dockerfile` na raiz do repositório** (multi-stage: `mcr.microsoft.com/dotnet/sdk` para `dotnet publish`, `mcr.microsoft.com/dotnet/aspnet` para execução). A Vercel o detecta e usa o preset *Container*.
2. **Porta**: o Kestrel escuta em `0.0.0.0` na porta da variável `PORT` (defina `PORT=8080` no projeto da Vercel). Escutar só em `localhost` ou em outra porta gera erro `502`.
3. **Sem estado local**: o sistema de arquivos não é persistente e não há processos em segundo plano entre requisições (`BackgroundService`, timers). Tudo que precisa persistir vai para o PostgreSQL.
4. **Logs** apenas em stdout/stderr (o logger padrão do ASP.NET Core já atende).
5. **HTTPS** é terminado pela Vercel: `UseHttpsRedirection` não deve causar redirecionamentos em loop atrás do proxy.
6. **Limites**: corpo de requisição/resposta de até ~4,5 MB.

O Container Runtime da Vercel está em **beta**. Se ele se mostrar instável, a alternativa recomendada é o **Google Cloud Run** (mesmo `Dockerfile`, região `southamerica-east1`, escala a zero, camada gratuita).

### Conexão com o Supabase

Como a API escala a zero e pode abrir várias instâncias, use a connection string do **pooler do Supabase em modo transação** (porta `6543`) e adicione `No Reset On Close=true` à connection string do Npgsql. Rode migrations (`dotnet ef database update`) pela conexão direta (porta `5432`), não pelo pooler.

## Contrato da API

### Autenticação (HMAC)

Um middleware valida **todas** as requisições antes dos controllers:

| Header | Valor |
|---|---|
| `X-Api-Key` | Identificador da aplicação cliente |
| `X-Api-Signature` | `Base64(HMAC-SHA256(mensagem = X-Api-Key, chave = segredo))` |

O segredo é lido da configuração em `ApiProjects:<valor do X-Api-Key>`.

| Situação | Status | Corpo |
|---|---|---|
| Header ausente | `401` | `{ "message": "Headers ausentes" }` |
| API key sem segredo configurado | `403` | `{ "message": "API Key inválida" }` |
| Assinatura diferente da calculada | `401` | `{ "message": "Assinatura inválida" }` |

O frontend gera esses headers com as mesmas regras; qualquer mudança no algoritmo exige alteração coordenada no `my-website`.

### Autenticação do administrador (token)

Além do HMAC, **toda requisição que não seja `GET`/`HEAD`/`OPTIONS` exige um token de administrador**, com exceção do próprio login. A regra é aplicada por middleware (`AdminTokenMiddleware`, logo após o HMAC) com negação por padrão: `POST`/`PUT`/`DELETE` de `/projects`, `/skills`, `/experiences` e `PUT /projects/{projectId}/skills/{skillId}/usage` (e qualquer rota de escrita futura). Os `GET` seguem só com o HMAC.

**Login**: `POST /auth/login` (também exige os headers HMAC).

| Item | Valor |
|---|---|
| Corpo | `{ "username": "…", "password": "…" }` |
| `200` | `{ "accessToken": "…", "tokenType": "Bearer", "expiresIn": 3600 }` |
| `401` | `{ "message": "Credenciais inválidas" }`: mesma resposta para usuário inexistente, senha errada, corpo vazio e credenciais não configuradas no servidor |
| `429` | `{ "message": "Muitas tentativas de login. Tente novamente mais tarde." }` com header `Retry-After` (segundos) |

**Uso do token**: header `Authorization: Bearer <accessToken>` nas escritas. Sem token, token inválido, adulterado ou expirado: `401` `{ "message": "Não autorizado" }` com `WWW-Authenticate: Bearer`, e nada é alterado. O token vale 1 hora, não é renovado e não é revogado no servidor (sair da sessão é ação do cliente).

**Formato do token**: `base64url(payload JSON { Sub, Iat, Exp }).base64url(HMAC-SHA256(payload, chave))`, assinado com `AdminAuth:TokenSigningKey` (mínimo de 32 caracteres; menor ou ausente = nenhum token é emitido nem aceito). Implementado em `AdminTokenService`, sem pacote adicional.

**Limite de tentativas**: 10 por 15 minutos por origem (IP do cliente, lido de `X-Forwarded-For` com `ForwardLimit = 1`, ou seja, o valor acrescentado pelo proxy mais próximo). Toda tentativa conta, certa ou errada. A 11ª dentro da janela recebe `429`, mesmo com a senha correta, até a tentativa mais antiga sair da janela; tentativas bloqueadas não prorrogam o bloqueio. O estado fica na tabela `LoginAttempts` do PostgreSQL (a API escala a zero e abre várias instâncias, sem estado local), com a origem gravada apenas como hash SHA-256. Ver `adrs/0004-admin-auth-api.md`.

**Logs**: falha de login, `429` e escrita negada são registradas (método, rota e prefixo do hash da origem), nunca senha, token ou o usuário informado.

### Endpoints

Iguais para `/skills`, `/projects` e `/experiences`:

| Método | Rota | Sucesso | Erros |
|---|---|---|---|
| GET | `/{recurso}` | `200` com lista | — |
| GET | `/{recurso}/{id}` | `200` com item | `404` |
| POST | `/{recurso}` | `201` com `{ "id": n }` e header `Location` | `400` |
| PUT | `/{recurso}/{id}` | `200` com `{ "success": true }` | `400`, `404` |
| DELETE | `/{recurso}/{id}` | `200` com `{ "success": true }` | `404` |

Rota adicional (escrita administrativa):

| Método | Rota | Sucesso | Erros |
|---|---|---|---|
| PUT | `/projects/{projectId}/skills/{skillId}/usage` | `200` com `{ "success": true }` | `400` (texto acima do limite), `404` (projeto, skill ou vínculo inexistente) |

Corpo: `{ "usage": "…", "usageBr": "…" }`. Cada campo tem até 500 caracteres (após remover espaços das pontas); vazio, `null` ou ausente grava `null` naquele idioma (apaga o uso). Os dois campos são gravados a cada chamada: para manter um idioma, reenvie o texto dele. O vínculo é criado ou removido apenas por `skillIds` em `POST`/`PUT /projects`.

Erros `400` e `404` retornam `{ "message": "…" }` com mensagem em português; um `400` de validação não grava nada. O frontend público consome apenas os `GET`; as escritas exigem o token de administrador (seção acima) e `401` tem precedência sobre `400`/`404`.

### Modelos (JSON em camelCase)

**Skill** — leitura (`GET /skills`, `GET /skills/{id}`) e escrita:

| Campo | Tipo | Observação |
|---|---|---|
| `id` | int | Somente leitura |
| `name` | string | |
| `description` | string | Inglês |
| `descriptionBr` | string | Português |
| `stars` | int | Nível |
| `yearsExperience` | int | |
| `urlImg` | string | |
| `capabilities` | `string[]` | O que o dono sabe fazer com a skill, em inglês, na ordem cadastrada. Lista vazia (nunca `null`) quando não cadastrado |
| `capabilitiesBr` | `string[]` | Idem, em português |
| `projects` | `SkillProject[]` | Somente leitura. Projetos em que a skill foi aplicada, ordenados por `id`; lista vazia quando não há vínculos. Não inclui as skills de cada projeto |

**SkillProject** — item de `projects` (somente leitura):

| Campo | Tipo | Observação |
|---|---|---|
| `id` | int | Id do projeto |
| `name` | string | |
| `shortDescription` / `shortDescriptionBr` | string | Descrição curta (inglês / português) |
| `startDate` / `endDate` | string `YYYY-MM-DD` ou `null` | Mesmas regras de **Project** |
| `aiUsage` | string | `none`, `assisted` ou `generated` |
| `usage` / `usageBr` | string ou `null` | Papel da skill neste projeto (inglês / português); `null` quando não cadastrado |

**Skill** — escrita (`POST`/`PUT`): os campos acima sem `id` e `projects`. Regras (violação → `400` com `{ "message": "…" }`, nada gravado):

| Campo | Regra |
|---|---|
| `capabilities` / `capabilitiesBr` | Opcionais (ausente ou `null` = lista vazia; no `PUT`, substitui a lista gravada). Até 15 itens por idioma; cada item não vazio e com até 150 caracteres (espaços das pontas são removidos); a ordem é preservada |

Dentro de **Project** (`skills`), a skill mantém o formato anterior (sem `capabilities`, `capabilitiesBr` e `projects`).

**Project** — leitura:

| Campo | Tipo | Observação |
|---|---|---|
| `id` | int | |
| `name` | string | |
| `description` / `descriptionBr` | string | Descrição completa (inglês / português) |
| `shortDescription` / `shortDescriptionBr` | string | Descrição curta (inglês / português) |
| `urlVideo`, `urlWebsite`, `urlGithub` | string | |
| `startDate` | string `YYYY-MM-DD` ou `null` | Início do projeto, com precisão de mês (dia sempre `01`). `null` só em projetos antigos ainda não preenchidos |
| `endDate` | string `YYYY-MM-DD` ou `null` | Fim do projeto, com precisão de mês (dia sempre `01`). `null` = em andamento |
| `aiUsage` | string | `none` (sem IA), `assisted` (dono desenvolveu com IA apoiando) ou `generated` (gerado majoritariamente por IA, com direção e revisão do dono). Projetos antigos: `none` até o preenchimento |
| `skills` | `Skill[]` | Habilidades do projeto |

**Project** — escrita (`POST`/`PUT`): os mesmos campos, sem `id`, trocando `skills` por `skillIds: int[]`. No `PUT`, `skillIds` substitui as skills do projeto: as skills mantidas preservam o uso (`usage`/`usageBr`) e as removidas são desvinculadas (o uso delas é descartado); sem `skillIds`, as skills não mudam. Regras de `startDate`, `endDate` e `aiUsage` (violação → `400` com `{ "message": "…" }`):

| Campo | Regra |
|---|---|
| `startDate` | Obrigatório, formato `YYYY-MM-DD`; o dia é normalizado para `01`; não pode ser posterior ao mês atual (UTC) |
| `endDate` | Opcional (`null` ou ausente = em andamento), formato `YYYY-MM-DD`; dia normalizado para `01`; não pode ser posterior ao mês atual nem anterior a `startDate` (mesmo mês é permitido) |
| `aiUsage` | Obrigatório: `none`, `assisted` ou `generated`, sem diferenciar maiúsculas; gravado em minúsculas |

A ordem da lista de `GET /projects` não depende dessas datas (o cliente ordena).

**Experience** — leitura (`GET /experiences`, `GET /experiences/{id}`; lista vazia = `200` com `[]`):

| Campo | Tipo | Observação |
|---|---|---|
| `id` | int | Somente leitura; a lista vem ordenada por `id` (o cliente ordena por período) |
| `company` / `companyBr` | string / string ou `null` | Empresa (inglês / português); `companyBr` `null` = o nome é o mesmo nos dois idiomas |
| `role` / `roleBr` | string | Cargo (inglês / português) |
| `location` / `locationBr` | string ou `null` | Local ou modalidade |
| `startDate` | string `YYYY-MM-DD` | Início, com precisão de mês (dia sempre `01`) |
| `endDate` | string `YYYY-MM-DD` ou `null` | Fim, com precisão de mês (dia sempre `01`); `null` = cargo atual |
| `activities` | `{ description, descriptionBr }[]` | O que foi feito, na ordem cadastrada; lista vazia (nunca `null`). Sem identificador público |
| `skills` | `Skill[]` | Mesmo formato de **Project** `skills` (sem `capabilities`, `capabilitiesBr` e `projects`), na ordem cadastrada; lista vazia (nunca `null`) |

**Experience** — escrita (`POST`/`PUT`): os mesmos campos, sem `id`, trocando `skills` por `skillIds: int[]`. `POST` → `201` com `{ "id": n }` e header `Location`; `PUT` e `DELETE` → `200` com `{ "success": true }`. Regras (violação → `400` com `{ "message": "…" }`, nada gravado; `404` para id inexistente em `GET {id}`, `PUT` e `DELETE`):

| Campo | Regra |
|---|---|
| `company`, `role`, `roleBr` | Obrigatórios, até 150 caracteres (espaços das pontas removidos) |
| `companyBr`, `location`, `locationBr` | Opcionais, até 150; vazio grava `null` |
| `startDate` | Obrigatório, `YYYY-MM-DD`; o dia é normalizado para `01`; não pode ser posterior ao mês atual (UTC) |
| `endDate` | Opcional (`null` ou ausente = atual); dia normalizado para `01`; não posterior ao mês atual nem anterior a `startDate` (mesmo mês é permitido) |
| `activities` | Até 15; cada item exige `description` e `descriptionBr` (até 500 caracteres, não vazios); a ordem enviada é preservada |
| `skillIds` | A ordem enviada é preservada; ids repetidos valem uma vez; ids inexistentes são ignorados em silêncio (como em `/projects`) |

No `PUT`, `activities` e `skillIds` ausentes ou `null` mantêm o que está gravado e `[]` remove tudo; os demais campos são substituídos (os obrigatórios continuam obrigatórios). No `POST`, ausentes = listas vazias. Períodos que se sobrepõem e vários cargos na mesma empresa são válidos. Excluir uma experiência remove suas atividades e vínculos; excluir uma skill remove só os vínculos dela.

Mudanças nesses modelos ou nas rotas são **breaking changes** para o `my-website` e devem ser entregues junto com a atualização dos tipos no frontend.

## Configuração

| Chave | Descrição |
|---|---|
| `ConnectionStrings:DefaultConnection` | Connection string do PostgreSQL |
| `ApiProjects:<api-key>` | Segredo HMAC de cada API key autorizada |
| `AdminAuth:Username` | Usuário do administrador. Ausente ou vazio: o login sempre recusa |
| `AdminAuth:Password` | Senha do administrador. Ausente ou vazia: o login sempre recusa |
| `AdminAuth:TokenSigningKey` | Chave que assina o token (aleatória, 32 caracteres ou mais). Ausente ou curta: o login recusa e nenhum token vale |
| `PORT` | Porta em que o Kestrel escuta no container (`8080`) |
| `ASPNETCORE_ENVIRONMENT` | `Production` na hospedagem; `Development` só localmente (habilita o Swagger) |

Valores reais nunca vão para `appsettings*.json` versionados: use User Secrets em desenvolvimento (`dotnet user-secrets`) e variáveis de ambiente do projeto na Vercel em produção (`ConnectionStrings__DefaultConnection`, `ApiProjects__<api-key>`, `AdminAuth__Username`, `AdminAuth__Password`, `AdminAuth__TokenSigningKey`). Em desenvolvimento: `dotnet user-secrets set "AdminAuth:Username" "<valor>"` (idem para os outros dois); nunca em `appsettings*.json`.

CORS deve permitir apenas as origens do `my-website` (produção e desenvolvimento local).

## Deploy (configurado)

- `Dockerfile` na raiz: build multi-stage do .NET 8; o Kestrel escuta em `0.0.0.0:${PORT}` (padrão 8080).
- Na Vercel: importar o repositório `api-projects` (preset *Container*, detectado pelo `Dockerfile`), definir `PORT=8080`, `ConnectionStrings__DefaultConnection` (pooler do Supabase, porta 6543, com `No Reset On Close=true`), `ApiProjects__<api-key>`, `AdminAuth__Username`, `AdminAuth__Password` e `AdminAuth__TokenSigningKey`.
- Antes do primeiro deploy: `dotnet ef database update` pela conexão direta (porta 5432; cria `LoginAttempts`; alternativa: `scripts/manual/apply-20261208-login-attempts.sql`) e `psql -f scripts/seed/002-skill-capabilities.sql`.
