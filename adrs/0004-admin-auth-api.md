# 0004 — Login do administrador, token e limite de tentativas compartilhado

- Data: 2026-12-08
- Status: Aceito

## Contexto

A spec `042-admin-auth-api` (em `my-website/.specs/`, implementada aqui) fecha um buraco: as escritas (`POST`/`PUT`/`DELETE`) só exigiam o HMAC, cuja chave é pública no bundle do site. É preciso um login do único administrador, um token com validade de 1 hora (sem renovação), a exigência do token em todas as escritas e um limite de 10 tentativas de login por 15 minutos por origem. Restrições: a API roda em container na Vercel, escala a zero, pode abrir várias instâncias e não tem estado local (`ARCHITECTURE.md`); credenciais e chave de assinatura só em configuração; padrão Controller → Service → DbContext; sem novas camadas.

## Decisão

1. **Limite de tentativas no PostgreSQL**: tabela `LoginAttempts` (`Id`, `OriginHash`, `AttemptedAt`, índice em `OriginHash` + `AttemptedAt`), criada por migration. A cada login o `AuthService` apaga as tentativas com mais de 15 minutos, **insere** a atual e conta as da origem na janela; acima de 10 remove a atual e responde `429` com `Retry-After`. Inserir antes de contar impede que requisições concorrentes (de instâncias diferentes) furem o limite; no pior caso bloqueiam a mais. Tentativas bloqueadas não são gravadas, então não prorrogam a janela. Toda tentativa conta (certa ou errada), como a spec define ("10 tentativas"). O estado sobrevive a reinícios e é visto por todas as instâncias porque está no banco que a API já usa.
2. **Origem**: IP do cliente pelo `ForwardedHeaders` (`X-Forwarded-For`, `ForwardLimit = 1`, redes e proxies conhecidos limpos porque a Vercel não tem IP fixo). Com `ForwardLimit = 1` vale só a entrada acrescentada pelo proxy mais próximo, então enviar um `X-Forwarded-For` falso não troca a origem. Gravada apenas como hash SHA-256 (sem IP em texto no banco).
3. **Token próprio, sem pacote novo**: `base64url(payload JSON {Sub, Iat, Exp}).base64url(HMAC-SHA256)`, assinado com `AdminAuth:TokenSigningKey` (mínimo de 32 caracteres), `Exp = emissão + 3600 s`. Validação com `CryptographicOperations.FixedTimeEquals` e o `TimeProvider` já injetado (testável). Expirado, adulterado, malformado, assinado com outra chave e chave ausente produzem o mesmo resultado (`401`).
4. **Exigência por middleware com negação por padrão**: `AdminTokenMiddleware`, depois do HMAC, exige `Authorization: Bearer` em todo método diferente de `GET`/`HEAD`/`OPTIONS`, exceto `POST /auth/login`. Uma rota de escrita nova nasce protegida sem precisar de atributo; as leituras e o contrato das escritas não mudam. O login também passa pelo HMAC.
5. **Credenciais em configuração**: `AdminAuth:Username`, `AdminAuth:Password`, `AdminAuth:TokenSigningKey` (variáveis `AdminAuth__*` / User Secrets). Usuário e senha são sempre comparados os dois, em tempo constante (SHA-256 de cada lado + `FixedTimeEquals`). Ausentes, o login recusa com a mesma resposta de credencial inválida (e um aviso no log). A mesma mensagem `401 "Credenciais inválidas"` cobre usuário inexistente e senha errada.
6. **Logs**: falha de login, `429` e escrita negada são logados com método, rota e prefixo do hash da origem; nunca senha, token nem o usuário digitado (um teste verifica).
7. **Resposta do login**: `{ accessToken, tokenType: "Bearer", expiresIn: 3600 }`.

## Alternativas consideradas

- **Contador em memória / `IMemoryCache` / `AddRateLimiter` do ASP.NET Core**: simples, mas por instância e perdido ao escalar a zero; contraria o requisito de valer entre instâncias e reinícios.
- **Redis (Upstash) ou outro serviço**: resolveria, mas adiciona infraestrutura, custo, pacote e segredo para um único usuário; o PostgreSQL já está lá.
- **Atualizar uma linha-contador por origem com `UPDATE ... RETURNING`**: mais enxuto, mas janela fixa em vez de deslizante e exige SQL específico do Npgsql (sem teste em InMemory); a tabela de eventos funciona nos dois.
- **JWT via `System.IdentityModel.Tokens.Jwt` / `Microsoft.AspNetCore.Authentication.JwtBearer`**: padrão conhecido, porém dois pacotes e configuração de esquema de autenticação para um token de um papel só. O formato próprio tem cerca de 70 linhas, está coberto por testes e pode migrar para JWT sem mudar o contrato (`Bearer`).
- **`[Authorize]`/atributo por ação**: fácil esquecer numa rota nova; o middleware nega por padrão.
- **Guardar hash PBKDF2/BCrypt da senha na configuração**: melhor contra vazamento da configuração, mas o dono precisaria gerar o hash; a configuração é o mesmo cofre (variáveis da Vercel) que já guarda os segredos. Evolução possível.
- **Contar só tentativas falhas**: libera força bruta contra a janela do próprio login correto e foge do texto da spec.

## Consequências

- Positivas: escrita só com token de 1 hora; limite correto com várias instâncias e reinícios; sem pacote nem infraestrutura novos; rotas futuras nascem protegidas.
- Negativas: um acesso ao banco (3 consultas pequenas) por login; o token não é revogável (vale até 1 hora); a senha fica em texto na configuração; o dono pode se bloquear por até 15 minutos; o limite depende de a API só ser alcançável pelo proxy da Vercel (se for exposta direto, `X-Forwarded-For` poderia ser forjado); IPs compartilhados (NAT) dividem a cota.
- Verificar após o deploy: o limite assume que o valor mais à direita de `X-Forwarded-For` é o cliente. Se o container da Vercel acrescentar um salto interno, todos compartilhariam uma origem (limite global) e qualquer um bloquearia o dono por 15 minutos. Conferir com duas redes diferentes (ou pelo prefixo do hash da origem nos logs) que a origem varia.
- A poda das tentativas expiradas roda em `SaveChanges` próprio e tolera `DbUpdateConcurrencyException` (outra instância apagou as mesmas linhas); a gravação da tentativa não depende dela.
- Sem a tabela `LoginAttempts` (migration não aplicada) o login responde `500`, mas as escritas continuam protegidas.
- Operação: definir `AdminAuth__Username`, `AdminAuth__Password` e `AdminAuth__TokenSigningKey` no servidor e rodar `dotnet ef database update` (cria `LoginAttempts`) antes de publicar. Trocar a chave invalida todos os tokens emitidos.
- Fora desta decisão: CORS permissivo (spec própria), renovação e revogação de tokens, vários usuários.
