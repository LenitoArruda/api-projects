using ApiProjetos.Migrations;
using ApiProjetos.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;

namespace ApiProjetos.Tests.Migrations
{
    public class AddProjectDatesAndAiUsageMigrationTests
    {
        private const string PreviousMigration = "20260811003115_criacao-coluna-url";
        private const string NewMigration = "20261129120000_AddProjectDatesAndAiUsage";

        private static PostgreDBSettings CreateNpgsqlContext(string connectionString)
        {
            var options = new DbContextOptionsBuilder<PostgreDBSettings>()
                .UseNpgsql(connectionString)
                .Options;

            return new PostgreDBSettings(options);
        }

        [Fact]
        public void Up_AddsNullableDateColumnsAndRequiredAiUsageWithNoneDefault()
        {
            var operations = new AddProjectDatesAndAiUsage().UpOperations
                .OfType<AddColumnOperation>()
                .ToDictionary(o => o.Name);

            Assert.Equal(3, operations.Count);
            Assert.All(operations.Values, o => Assert.Equal("Projects", o.Table));

            Assert.Equal("date", operations["StartDate"].ColumnType);
            Assert.True(operations["StartDate"].IsNullable);
            Assert.Equal("date", operations["EndDate"].ColumnType);
            Assert.True(operations["EndDate"].IsNullable);

            Assert.Equal("text", operations["AiUsage"].ColumnType);
            Assert.False(operations["AiUsage"].IsNullable);
            Assert.Equal("none", operations["AiUsage"].DefaultValue);
        }

        [Fact]
        public void Down_DropsTheThreeColumns()
        {
            var operations = new AddProjectDatesAndAiUsage().DownOperations;

            Assert.All(operations, o => Assert.IsType<DropColumnOperation>(o));
            var dropped = operations.Cast<DropColumnOperation>().ToList();
            Assert.Equal(3, dropped.Count);
            Assert.All(dropped, o => Assert.Equal("Projects", o.Table));
            Assert.Equal(
                new[] { "AiUsage", "EndDate", "StartDate" },
                dropped.Select(o => o.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
        }

        [Fact]
        public void Migration_IsRegisteredAfterPreviousMigration()
        {
            using var context = CreateNpgsqlContext("Host=localhost;Database=model_check");

            var migrations = context.Database.GetMigrations().ToList();
            Assert.Contains(NewMigration, migrations);
            Assert.True(migrations.IndexOf(NewMigration) > migrations.IndexOf(PreviousMigration));
        }

        [PostgresFact]
        public async Task UpAndDown_OnCleanDatabase_PreservesExistingProjectsAndRemovesColumns()
        {
            var connectionString = new NpgsqlConnectionStringBuilder(
                Environment.GetEnvironmentVariable(PostgresFactAttribute.ConnectionStringVariable))
            {
                Database = $"apiprojetos_migration_{Guid.NewGuid():N}"
            }.ConnectionString;

            await using var context = CreateNpgsqlContext(connectionString);
            var migrator = context.GetService<IMigrator>();

            try
            {
                await migrator.MigrateAsync(PreviousMigration);
                await context.Database.ExecuteSqlRawAsync(
                    "INSERT INTO \"Projects\" (\"Name\", \"Description\", \"UrlGithub\") " +
                    "VALUES ('Legacy', 'Old project', 'https://github.com/example/legacy')");

                await migrator.MigrateAsync(NewMigration);

                var project = await context.Projects.AsNoTracking().SingleAsync();
                Assert.Equal("Legacy", project.Name);
                Assert.Equal("Old project", project.Description);
                Assert.Equal("https://github.com/example/legacy", project.UrlGithub);
                Assert.Null(project.StartDate);
                Assert.Null(project.EndDate);
                Assert.Equal("none", project.AiUsage);

                await migrator.MigrateAsync(PreviousMigration);

                var columns = await context.Database
                    .SqlQueryRaw<string>(
                        "SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_name = 'Projects'")
                    .ToListAsync();
                Assert.DoesNotContain("StartDate", columns);
                Assert.DoesNotContain("EndDate", columns);
                Assert.DoesNotContain("AiUsage", columns);
                Assert.Contains("Name", columns);

                var names = await context.Database
                    .SqlQueryRaw<string>("SELECT \"Name\" AS \"Value\" FROM \"Projects\"")
                    .ToListAsync();
                Assert.Equal(new[] { "Legacy" }, names);
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }
    }
}
