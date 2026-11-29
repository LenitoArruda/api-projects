namespace ApiProjetos.Tests.Support
{
    public sealed class PostgresFactAttribute : FactAttribute
    {
        public const string ConnectionStringVariable = "APIPROJETOS_TEST_POSTGRES";

        public PostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionStringVariable)))
            {
                Skip = $"Defina {ConnectionStringVariable} com a connection string de um PostgreSQL de teste para executar.";
            }
        }
    }
}
