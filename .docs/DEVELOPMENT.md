# Desenvolvimento

Regras obrigatórias para qualquer tarefa que toque código: funcionalidade, mudança ou correção. Elas descrevem o padrão **que o projeto já usa**: siga-o em vez de introduzir novas camadas ou projetos.

## Princípios

- **Simplicidade primeiro**: a API é pequena (dois recursos, leitura pelo site e escrita administrativa). Não adicione repositórios, MediatR, CQRS ou novos projetos na solução sem pedido explícito.
- **Clean Code**: nomes que revelam intenção, métodos pequenos, sem código morto ou comentado.
- **DRY + WET equilibrados**: duplicar uma vez é aceitável (WET — *write everything twice*); na terceira ocorrência, extraia a abstração (DRY).
- **TDD**: escreva o teste que falha, implemente o mínimo para passar, refatore.

## Estrutura da solução

Um único projeto ASP.NET Core (`api-projects`), organizado por pastas:

```
api-projects/                      # raiz do repositório (solução .NET ApiProjetos)
├── ApiProjetos.sln
├── .docs/
├── ApiProjetos/                   # projeto da API
│   ├── Program.cs                 # DI, Swagger, CORS, middlewares, pipeline
│   ├── Controllers/               # um controller por recurso: ProjectController, SkillController, ExperienceController (e AuthController para o login)
│   ├── Services/
│   │   ├── Projects/              # ProjectService, ProjectInputDto, ProjectOutputDto
│   │   ├── Skills/                # SkillService, SkillInputDto, SkillOutputDto
│   │   ├── Experiences/           # ExperienceService, ExperienceInputDto, ExperienceOutputDto
│   │   └── Auth/                  # AuthService (login e limite de tentativas), AdminTokenService (emite/valida token)
│   ├── Domains/Entities/          # entidades EF Core: Project, Skill, Experience (e as de junção/filhas)
│   ├── Models/PostgreDBSettings.cs  # DbContext
│   ├── Middlewares/               # HmacValidationMiddleware, AdminTokenMiddleware
│   ├── Migrations/                # migrations do EF Core
│   └── appsettings*.json
└── ApiProjetos.Tests/             # testes xUnit (criar ao escrever o primeiro teste)
```

## Fluxo de uma requisição

```
HTTP → HmacValidationMiddleware → AdminTokenMiddleware (escritas) → Controller → Service → PostgreDBSettings (DbContext) → PostgreSQL
```

| Peça | Responsabilidade | Não deve |
|---|---|---|
| Controller | Receber a requisição, chamar o service e mapear o resultado para HTTP (`Ok`, `NotFound`, `CreatedAtAction`) | Conter regra de negócio ou acessar o `DbContext` |
| Service | Regra de negócio e acesso a dados via `PostgreDBSettings` injetado | Conhecer `HttpContext` ou retornar `IActionResult` |
| InputDto | Corpo de `POST`/`PUT`; converte para entidade (`ToSkill()`, `ToProject(context)`) e aplica alterações (`Update(original)`) | Ser retornado ao cliente |
| OutputDto | Resposta da API; construído a partir da entidade (`new SkillOutputDto(skill)`) | Expor propriedades de navegação cíclicas |
| Entity | Mapeamento da tabela (`[Table("…")]`) e relacionamentos | Ser exposta diretamente pelo controller |

## Como adicionar ou alterar um recurso

1. **Entidade** em `Domains/Entities/` e `DbSet` em `PostgreDBSettings` (relacionamentos em `OnModelCreating`).
2. **Migration**: `dotnet ef migrations add NomeDescritivo` (PascalCase, em inglês). Nunca edite uma migration já aplicada.
3. **DTOs** em `Services/<Recurso>/`: `<Recurso>InputDto` com `To<Recurso>()` e `Update()`; `<Recurso>OutputDto` com construtor a partir da entidade.
4. **Service** em `Services/<Recurso>/<Recurso>Service.cs`, registrado em `Program.cs` com `AddScoped`.
5. **Controller** em `Controllers/<Recurso>Controller.cs`, com `[ApiController]`, `[Route("<recursos>")]` e `[SwaggerOperation]` em cada ação.
6. Atualize o contrato em `ARCHITECTURE.md` e, se o site consumir o recurso, os tipos do `my-website`.

## Convenções

- Classes, métodos, propriedades e migrations em inglês e `PascalCase`; mensagens de erro da API em português (`{ "message": "Projeto não encontrado" }`).
- Rotas no plural e minúsculas (`/projects`, `/skills`).
- Campos de texto exibidos no site sempre em par: inglês sem sufixo e português com sufixo `Br`.
- `async`/`await` em todo acesso ao banco; use `Include` para carregar relacionamentos que o OutputDto expõe.
- Siga o `ProjectController` como referência de tratamento de erros: sem `try/catch` só para relançar. Nunca devolva `ex.Message` ou stack trace ao cliente.
- Nullable reference types está habilitado: não adicione novos avisos de nulidade.

## Testes (xUnit)

- Projeto `ApiProjetos.Tests` na mesma solução (xUnit).
- **Services**: teste com `PostgreDBSettings` sobre um banco de teste (EF Core InMemory para regras simples; PostgreSQL de teste quando o comportamento depender do banco).
- **Endpoints**: teste com `WebApplicationFactory<Program>`, incluindo os casos do middleware HMAC (`401`/`403`).
- Nomeie testes pelo comportamento: `Metodo_Cenario_ResultadoEsperado`.
- Corrigiu um bug? Primeiro escreva o teste que o reproduz.

## Segurança

- Segredos apenas em User Secrets ou variáveis de ambiente (ver `ARCHITECTURE.md`); nunca em `appsettings*.json`.
- CORS restrito às origens do `my-website` em produção.
- Escritas exigem o token do administrador (`AdminTokenMiddleware`, negação por padrão): uma rota nova com `POST`/`PUT`/`DELETE`/`PATCH` já nasce protegida; só `POST /auth/login` é exceção. Para testar escritas, use `ApiFactory.CreateAdminClient()` (HMAC + token); `CreateSignedClient()` envia só o HMAC. O relógio dos testes é `ApiFactory.Time` (`ManualTimeProvider`).
- Nunca logue senha, token ou usuário informado no login.
