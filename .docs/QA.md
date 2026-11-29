# QA

Execute todos os comandos abaixo, a partir da raiz da solução e nesta ordem, após qualquer mudança de código. A tarefa só está concluída quando todos passam sem erros.

## Comandos

| # | Comando | O que faz |
|---|---|---|
| 1 | `dotnet format` | Corrige formatação e estilo |
| 2 | `dotnet build` | Compila a solução; não pode haver erros nem avisos novos |
| 3 | `dotnet test` | Executa os testes xUnit de `ApiProjetos.Tests` |
| 4 | `docker build -t apiprojetos .` | Garante que a imagem de hospedagem continua construindo (quando a tarefa mexer em dependências, `Program.cs` ou `Dockerfile`) |

Se a tarefa alterou o modelo de dados, gere a migration (`dotnet ef migrations add <Nome>`) e confirme que ela aplica num banco limpo (`dotnet ef database update`).

## Checklist manual

Inclua no relatório final os passos manuais específicos da tarefa, cobrindo no mínimo:

- [ ] Endpoints alterados testados pelo Swagger (`/swagger`, ambiente `Development`) com headers HMAC válidos.
- [ ] Requisição sem headers retorna `401`; com assinatura inválida, `401`; com API key desconhecida, `403`.
- [ ] Respostas seguem o contrato de `ARCHITECTURE.md` (campos em camelCase, status corretos).
- [ ] Campos bilíngues preenchidos e retornados corretamente.
- [ ] Nenhum segredo adicionado a arquivos versionados.
- [ ] Se mexeu em hospedagem: container sobe com `docker run -e PORT=8080 -p 8080:8080 apiprojetos` e responde com headers HMAC válidos.
- [ ] Se o contrato mudou: tipos e chamadas do `my-website` atualizados na mesma entrega.
