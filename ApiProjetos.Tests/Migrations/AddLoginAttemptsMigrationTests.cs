using ApiProjetos.Migrations;
using ApiProjetos.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;

namespace ApiProjetos.Tests.Migrations
{
    public class AddLoginAttemptsMigrationTests
    {
        private const string PreviousMigration = "20261130143814_AddProfessionalExperiences";

        private static PostgreDBSettings CreateNpgsqlContext(string connectionString)
        {
            var options = new DbContextOptionsBuilder<PostgreDBSettings>().UseNpgsql(connectionString).Options;
            return new PostgreDBSettings(options);
        }

        [Fact]
        public void Up_OnlyCreatesTheLoginAttemptsTableAndItsIndex()
        {
            var operations = new AddLoginAttempts().UpOperations;

            Assert.All(operations, o => Assert.True(o is CreateTableOperation or CreateIndexOperation));
            Assert.Equal("LoginAttempts", operations.OfType<CreateTableOperation>().Single().Name);
        }

        [Fact]
        public void Down_OnlyDropsTheLoginAttemptsTable()
        {
            var operations = new AddLoginAttempts().DownOperations;

            Assert.Equal("LoginAttempts", Assert.IsType<DropTableOperation>(Assert.Single(operations)).Name);
        }

        [PostgresFact]
        public async Task UpAndDown_OnCleanDatabase_CreatesAndDropsTheTable()
        {
            var baseConnection = new NpgsqlConnectionStringBuilder(
                Environment.GetEnvironmentVariable(PostgresFactAttribute.ConnectionStringVariable));
            var connectionString = new NpgsqlConnectionStringBuilder(baseConnection.ConnectionString)
            {
                Database = $"apiprojetos_migration_{Guid.NewGuid():N}"
            }.ConnectionString;

            await using var context = CreateNpgsqlContext(connectionString);
            try
            {
                var migrator = context.GetService<IMigrator>();
                await migrator.MigrateAsync();
                Assert.Equal(0, await context.LoginAttempts.CountAsync());

                await migrator.MigrateAsync(PreviousMigration);
                var tables = await context.Database
                    .SqlQueryRaw<string>("select table_name as \"Value\" from information_schema.tables where table_name = 'LoginAttempts'")
                    .ToListAsync();
                Assert.Empty(tables);
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }
    }
}
