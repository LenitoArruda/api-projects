# Plano — 042 Admin: login e proteção das escritas na API

> Spec: `my-website/.specs/042-admin-auth-api.md` (spec do épico de admin, implementada neste repositório)
> Status: done (pendente de QA em PostgreSQL real e `docker build`)
> Data: 2026-12-08

## 1. Contexto

As rotas `POST`/`PUT`/`DELETE` só exigem o HMAC, cuja chave é pública no bundle do site. A API roda em container na Vercel, escala a zero e não tem estado local (`ARCHITECTURE.md`).

## 2. Objetivo e critérios de aceite

Login do administrador que emite token de 1 hora; token obrigatório em toda escrita; 10 tentativas de login por 15 min por origem, válidas entre instâncias e reinícios.

| # | Critério (seção 14 da spec) | Teste |
|---|---|---|
| A1 | Credenciais corretas → token e validade | Endpoint + Service |
| A2 | Credenciais erradas → `401`, mensagem igual (usuário inexistente x senha errada) | Endpoint + Service |
| A3 | 11ª tentativa em 15 min → `429`, mesmo com senha correta, até a janela liberar | Endpoint + Service (relógio controlado) |
| A4 | Token com mais de 1 hora → `401` na escrita | Endpoint + Service |
| A5 | Toda rota de escrita sem token, inválido, adulterado ou expirado → `401` e nada alterado | Endpoint (todas as 10 rotas) |
| A6 | Token válido + HMAC → escrita como hoje | Endpoint (existentes, agora autenticados) |
| A7 | `GET` com HMAC sem token → como hoje | Endpoint |
| A8 | Credenciais não configuradas → login recusado | Endpoint + Service |

## 3. Escopo

### Dentro

`POST /auth/login`; middleware que exige o token nas escritas; tabela de tentativas no PostgreSQL; configuração; docs dos dois repositórios; ADR.

### Fora

Telas (043–045), vários usuários, papéis, recuperação de senha, renovação do token, revogação no servidor, CORS (decisão aberta, spec própria).

## 4. Abordagem técnica

- **Token**: formato próprio compacto `base64url(payload JSON {sub, iat, exp}).base64url(HMAC-SHA256)`, assinado com `AdminAuth:TokenSigningKey` (mín. 32 caracteres). Sem pacote novo (JWT exigiria `System.IdentityModel.Tokens.Jwt`). Validação: assinatura em tempo constante, depois `exp` (via `TimeProvider`). Expirado, adulterado e malformado são indistinguíveis (`401`).
- **Exigência do token**: `AdminTokenMiddleware`, logo após o HMAC, com negação por padrão: todo método diferente de `GET`/`HEAD`/`OPTIONS` exige `Authorization: Bearer`, exceto `POST /auth/login`. Rotas de escrita futuras nascem protegidas.
- **Limite de tentativas**: tabela `LoginAttempts` (`Id`, `OriginHash`, `AttemptedAt`) no PostgreSQL, índice em (`OriginHash`, `AttemptedAt`). A cada login: apaga tentativas com mais de 15 min, insere a atual, conta as da origem na janela; se > 10, remove a atual e responde `429` (tentativas bloqueadas não prorrogam a janela). Inserir antes de contar evita que requisições concorrentes furem o limite. Toda tentativa conta (certa ou errada). Origem = IP do cliente (`X-Forwarded-For` via `ForwardedHeaders`, `ForwardLimit = 1`), gravado só como hash SHA-256.
- **Login** (`AuthService`): limite → credenciais. Usuário e senha comparados sempre os dois, em tempo constante (SHA-256 de cada lado + `FixedTimeEquals`); sem usuário/senha/chave configurados recusa com a mesma resposta de credencial inválida e registra aviso.
- **Resposta**: `{ "accessToken", "tokenType": "Bearer", "expiresIn": 3600 }`. Falhas: `401 { "message": "Credenciais inválidas" }`, `429 { "message": "Muitas tentativas…" }` com `Retry-After`; escrita sem token: `401 { "message": "Não autorizado" }` + `WWW-Authenticate: Bearer`.
- **Logs**: falha de login, `429` e escrita negada, sem senha, token ou usuário informado.

Observações da execução: testes de endpoint existentes passam a usar `CreateAdminClient()` nas escritas (HMAC + token); a asserção "é a última migration" do teste da spec 003 virou "está registrada". ADR: `adrs/0004-admin-auth-api.md`.

## 5. Arquivos e áreas afetadas

| Ação | Arquivo |
|---|---|
| Criar | `ApiProjetos/Services/Auth/` (`AuthService`, `AdminTokenService`, `LoginInputDto`, `LoginOutputDto`, `LoginResult`), `Controllers/AuthController.cs`, `Middlewares/AdminTokenMiddleware.cs`, `Domains/Entities/LoginAttempt.cs` |
| Alterar | `Models/PostgreDBSettings.cs`, `Program.cs` (DI, ForwardedHeaders, middleware, Swagger Bearer), migration `AddLoginAttempts` + snapshot |
| Criar (testes) | `Endpoints/AuthEndpointsTests.cs`, `Services/AuthServiceTests.cs`, `Services/AdminTokenServiceTests.cs`, `Migrations/AddLoginAttemptsMigrationTests.cs`, `Support/ManualTimeProvider.cs` |
| Alterar (testes) | `Support/ApiFactory.cs` (credenciais de teste, `CreateAdminClient`), testes de endpoint existentes passam a usar o cliente autenticado nas escritas |
| Alterar | `.docs/ARCHITECTURE.md`, `BUSINESS.md`, `DEVELOPMENT.md`; `adrs/0004-admin-auth-api.md`; `my-website/.docs/ARCHITECTURE.md` (sem commit) |

## 6. Passos de implementação

- [x] 1. Plano e status `implementing` na spec.
- [x] 2. Testes (token, serviço, endpoints, migration), escritos junto com o código (não red-first estrito); verificação por mutação: com o middleware desligado, 50 testes falham.
- [x] 3. Entidade `LoginAttempt`, `DbSet`, migration.
- [x] 4. `AdminTokenService` e `AuthService`.
- [x] 5. `AuthController`, `AdminTokenMiddleware`, `Program.cs`.
- [x] 6. Ajustar testes existentes (cliente autenticado).
- [x] 7. Docs dos dois repositórios, ADR.
- [~] 8. QA: `build` e `test` verdes (253 aprovados, 5 ignorados); `dotnet format` sem pendências nos arquivos novos; **pendentes**: `docker build` (daemon parado) e os `[PostgresFact]` (sem PostgreSQL de teste).
- [x] 9. Status da spec e do plano; commits.

## 7. Riscos e mitigação

| Risco | Mitigação |
|---|---|
| IP spoofado por `X-Forwarded-For` burla o limite | `ForwardLimit = 1` (só o valor acrescentado pelo proxy mais próximo); a API só é alcançável pela Vercel. Se for exposta direto, revisar |
| Dono bloqueado por 15 min | Esperar a janela; documentado |
| Chave/credenciais ausentes em produção | Login recusa (nunca libera); `README` de configuração em `ARCHITECTURE.md` |
| Token vazado vale 1 h | Validade curta; sem revogação (decisão da spec) |
| Tabela cresce | Poda a cada login; só 15 min de histórico |

## 8. Plano de testes

xUnit: `AdminTokenServiceTests` (emite/valida, expirado, adulterado, lixo, chave ausente); `AuthServiceTests` (A1–A3, A8, janela com relógio manual, origens independentes, poda); `AuthEndpointsTests` (A1–A8, todas as rotas de escrita, `GET` aberto, HMAC ainda exigido no login, `Retry-After`, origens via `X-Forwarded-For`); migration (`Up` só cria tabela/índice; `[PostgresFact]` em banco real).

## 9. QA manual

Swagger em `Development`: login → copiar token → `Authorize` → `POST /skills`; sem token deve dar `401`.

## 10. Rollout e rollback

1. Definir no servidor `AdminAuth__Username`, `AdminAuth__Password`, `AdminAuth__TokenSigningKey`.
2. `dotnet ef database update` (conexão direta, porta 5432) para criar `LoginAttempts`.
3. Publicar; conferir `GET` ok e escrita sem token `401`.
4. Rollback: reverter a API reabre a escrita (só com as telas de admin também revertidas); `Down` da migration remove a tabela.
