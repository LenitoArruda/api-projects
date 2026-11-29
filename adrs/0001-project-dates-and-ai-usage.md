# 0001 — Datas de projeto com precisão de mês e nível de uso de IA

- Data: 2026-11-29
- Status: Aceito

## Contexto

A spec `001-project-timeline-ai-fields` adiciona `startDate`, `endDate` e `aiUsage` ao recurso `Project` para a linha do tempo e a tag de IA do `my-website`. As datas têm precisão de mês, datas futuras são rejeitadas, `aiUsage` aceita três valores sem diferenciar maiúsculas, e os erros devem ser `400` com `{ "message": "…" }` em português, sem gravar nada. Os projetos existentes não podem perder dados e não devem receber datas inventadas. O projeto mantém o padrão Controller → Service → DbContext num único projeto.

## Decisão

1. **Tipo de coluna**: `DateOnly?` na entidade, mapeado pelo Npgsql para `date` (não `timestamp`). O valor é sempre o dia `01` do mês; não há fuso nem hora para converter.
2. **`aiUsage` como string** (`text NOT NULL`), não enum nem tabela: legível no banco e na API e extensível. A migration adiciona a coluna com `DEFAULT 'none'`, o que preenche os projetos existentes; as datas entram como `NULL`. O `Down` remove as três colunas (descarta os valores, como previsto na spec).
3. **Entrada como string**: `ProjectInputDto` recebe `startDate`, `endDate` e `aiUsage` como `string?`. Com `DateOnly?`, um formato inválido seria rejeitado pelo model binding com `ProblemDetails` em inglês, fora do contrato `{ "message": "…" }` em português.
4. **Validação e normalização no `ProjectService`**: o service valida, normaliza o dia para `01`, grava `aiUsage` em minúsculas e devolve um `ProjectWriteResult` (sucesso com id, inválido com mensagem, não encontrado). O controller apenas mapeia para `201`/`200`/`400`/`404`. No `PUT`, a validação ocorre antes da busca (corpo inválido → `400` mesmo se o id não existir).
5. **"Mês atual" via `TimeProvider`** (`TimeProvider.System` registrado como singleton; relógio fixo nos testes), calculado em UTC.
6. **Swagger**: habilitado `EnableAnnotations()` (as anotações `[SwaggerOperation]` existentes não tinham efeito), com `[SwaggerSchema]` nos campos novos e `[SwaggerResponse]` nas ações de projetos.
7. **Testes**: novo projeto `ApiProjetos.Tests` (xUnit). Service com EF Core InMemory; endpoints com `WebApplicationFactory<Program>` (InMemory, relógio fixo e segredo HMAC de teste), o que exigiu `public partial class Program { }`. A migration é coberta por testes das operações de `Up`/`Down`, por `HasPendingModelChanges()` (snapshot coerente com o modelo, sem banco) e por um teste em PostgreSQL limpo, executado só quando `APIPROJETOS_TEST_POSTGRES` está definida.

## Alternativas consideradas

- **`timestamp`/`timestamptz`**: introduz hora e fuso sem necessidade e arrisca deslocar o mês na conversão.
- **Enum C# (`int` ou string via conversão)**: exigiria conversor e mapeamento no JSON; a string simples já atende e é estável no contrato.
- **Exceção de validação capturada no controller**: usa exceção para fluxo esperado e tenderia a devolver `ex.Message`, proibido em `DEVELOPMENT.md`.
- **Data Annotations/FluentValidation no DTO**: as regras dependem do mês atual e da normalização; FluentValidation seria um pacote e padrão novos; o requisito pede a regra testável no service.
- **Mês atual no fuso de Brasília**: depende de tzdata no container; a diferença de até três horas na virada do mês é aceitável.
- **Testcontainers para o teste de migration**: adicionaria pacote e dependência de Docker em todo `dotnet test`; o teste condicionado a variável de ambiente mantém a suíte rodando sem banco.

## Consequências

- Leitura só ganha campos: o site atual continua funcionando. A escrita passa a exigir `startDate` e `aiUsage` (só o dono escreve).
- Projetos antigos aparecem com `aiUsage` `none` e datas `null` até o dono preencher; isso deve acontecer antes de publicar o frontend (`my-website` spec `011`).
- A migration foi escrita à mão (sem SDK .NET no ambiente de implementação): rodar `dotnet ef migrations list`, os testes (`HasPendingModelChanges`) e `dotnet ef database update` num banco limpo antes do deploy. Se o EF gerar diferenças, regenerar a migration com `dotnet ef migrations add AddProjectDatesAndAiUsage` e manter o `defaultValue: "none"`.
- `TimeProvider` passa a ser dependência do `ProjectService`.
