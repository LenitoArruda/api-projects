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
| `ProjectSkill` | Junção muitos-para-muitos entre projetos e habilidades (gerada pelo EF Core) |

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

### Endpoints

Iguais para `/skills` e `/projects`:

| Método | Rota | Sucesso | Erros |
|---|---|---|---|
| GET | `/{recurso}` | `200` com lista | — |
| GET | `/{recurso}/{id}` | `200` com item | `404` |
| POST | `/{recurso}` | `201` com `{ "id": n }` e header `Location` | `400` |
| PUT | `/{recurso}/{id}` | `200` com `{ "success": true }` | `400`, `404` |
| DELETE | `/{recurso}/{id}` | `200` com `{ "success": true }` | `404` |

Erros `400` e `404` retornam `{ "message": "…" }` com mensagem em português; um `400` de validação não grava nada. O frontend consome apenas os dois `GET`.

### Modelos (JSON em camelCase)

**Skill** — leitura e escrita:

| Campo | Tipo | Observação |
|---|---|---|
| `id` | int | Somente leitura |
| `name` | string | |
| `description` | string | Inglês |
| `descriptionBr` | string | Português |
| `stars` | int | Nível |
| `yearsExperience` | int | |
| `urlImg` | string | |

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

**Project** — escrita (`POST`/`PUT`): os mesmos campos, sem `id`, trocando `skills` por `skillIds: int[]`. Regras de `startDate`, `endDate` e `aiUsage` (violação → `400` com `{ "message": "…" }`):

| Campo | Regra |
|---|---|
| `startDate` | Obrigatório, formato `YYYY-MM-DD`; o dia é normalizado para `01`; não pode ser posterior ao mês atual (UTC) |
| `endDate` | Opcional (`null` ou ausente = em andamento), formato `YYYY-MM-DD`; dia normalizado para `01`; não pode ser posterior ao mês atual nem anterior a `startDate` (mesmo mês é permitido) |
| `aiUsage` | Obrigatório: `none`, `assisted` ou `generated`, sem diferenciar maiúsculas; gravado em minúsculas |

A ordem da lista de `GET /projects` não depende dessas datas (o cliente ordena).

Mudanças nesses modelos ou nas rotas são **breaking changes** para o `my-website` e devem ser entregues junto com a atualização dos tipos no frontend.

## Configuração

| Chave | Descrição |
|---|---|
| `ConnectionStrings:DefaultConnection` | Connection string do PostgreSQL |
| `ApiProjects:<api-key>` | Segredo HMAC de cada API key autorizada |
| `PORT` | Porta em que o Kestrel escuta no container (`8080`) |
| `ASPNETCORE_ENVIRONMENT` | `Production` na hospedagem; `Development` só localmente (habilita o Swagger) |

Valores reais nunca vão para `appsettings*.json` versionados: use User Secrets em desenvolvimento (`dotnet user-secrets`) e variáveis de ambiente do projeto na Vercel em produção (`ConnectionStrings__DefaultConnection`, `ApiProjects__<api-key>`).

CORS deve permitir apenas as origens do `my-website` (produção e desenvolvimento local).
