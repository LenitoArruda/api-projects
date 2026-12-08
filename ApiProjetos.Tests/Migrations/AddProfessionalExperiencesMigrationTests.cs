using ApiProjetos.Domains.Entities;
using ApiProjetos.Migrations;
using ApiProjetos.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;

namespace ApiProjetos.Tests.Migrations
{
    public class AddProfessionalExperiencesMigrationTests
    {
        private const string PreviousMigration = "20261129130000_AddSkillCapabilitiesAndProjectSkillUsage";
        private const string NewMigration = "20261130143814_AddProfessionalExperiences";

        private static readonly string[] NewTables = { "ExperienceActivities", "ExperienceSkills", "Experiences" };

        private static PostgreDBSettings CreateNpgsqlContext(string connectionString)
        {
            var options = new DbContextOptionsBuilder<PostgreDBSettings>()
                .UseNpgsql(connectionString)
                .Options;

            return new PostgreDBSettings(options);
        }

        private static string NewDatabaseConnectionString() =>
            new NpgsqlConnectionStringBuilder(
                Environment.GetEnvironmentVariable(PostgresFactAttribute.ConnectionStringVariable))
            {
                Database = $"apiprojetos_migration_{Guid.NewGuid():N}"
            }.ConnectionString;

        [Fact]
        public void Up_OnlyCreatesTheThreeNewTablesAndTheirIndexes()
        {
            var operations = new AddProfessionalExperiences().UpOperations;

            Assert.All(operations, o => Assert.True(o is CreateTableOperation or CreateIndexOperation));
            Assert.Equal(
                NewTables,
                operations.OfType<CreateTableOperation>().Select(o => o.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
            Assert.All(
                operations.OfType<CreateIndexOperation>(),
                o => Assert.Contains(o.Table, NewTables));
        }

        [Fact]
        public void Down_DropsExactlyTheThreeNewTables()
        {
            var operations = new AddProfessionalExperiences().DownOperations;

            Assert.All(operations, o => Assert.IsType<DropTableOperation>(o));
            Assert.Equal(
                NewTables,
                operations.Cast<DropTableOperation>().Select(o => o.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
        }

        [Fact]
        public void Snapshot_MatchesCurrentModel_AndNewMigrationIsRegistered()
        {
            using var context = CreateNpgsqlContext("Host=localhost;Database=model_check");

            Assert.False(context.Database.HasPendingModelChanges());
            Assert.Contains(NewMigration, context.Database.GetMigrations());
        }

        [Fact]
        public void Model_CascadesExperienceDeletesToChildrenAndSkillDeletesToLinksOnly()
        {
            using var context = CreateNpgsqlContext("Host=localhost;Database=model_check");

            var activity = context.Model.FindEntityType(typeof(ExperienceActivity))!;
            Assert.Equal(
                DeleteBehavior.Cascade,
                Assert.Single(activity.GetForeignKeys()).DeleteBehavior);

            var link = context.Model.FindEntityType(typeof(ExperienceSkill))!;
            Assert.All(link.GetForeignKeys(), fk => Assert.Equal(DeleteBehavior.Cascade, fk.DeleteBehavior));

            var skill = context.Model.FindEntityType(typeof(Skill))!;
            Assert.DoesNotContain(
                skill.GetNavigations(),
                n => n.TargetEntityType.ClrType == typeof(ExperienceSkill) || n.TargetEntityType.ClrType == typeof(Experience));
        }

        [PostgresFact]
        public async Task UpAndDown_OnDatabaseWithData_LeavesExistingTablesIdentical()
        {
            await using var context = CreateNpgsqlContext(NewDatabaseConnectionString());
            var migrator = context.GetService<IMigrator>();

            try
            {
                await migrator.MigrateAsync(PreviousMigration);
                await context.Database.ExecuteSqlRawAsync(
                    "INSERT INTO \"Projects\" (\"Id\", \"Name\") OVERRIDING SYSTEM VALUE VALUES (5, 'Portfolio'), (6, 'Legacy');" +
                    "INSERT INTO \"Skills\" (\"Id\", \"Name\", \"Stars\", \"YearsExperience\") OVERRIDING SYSTEM VALUE " +
                    "VALUES (10, 'React', 5, 4), (11, 'Node.js', 4, 3);" +
                    "INSERT INTO \"ProjectSkill\" (\"ProjectsId\", \"SkillsId\", \"Usage\") VALUES (5, 10, 'Built the UI'), (5, 11, NULL), (6, 10, NULL);");
                var before = await ReadExistingTables(context);

                await migrator.MigrateAsync(NewMigration);

                Assert.Equal(before, await ReadExistingTables(context));
                Assert.Equal(NewTables, await ReadNewTables(context));

                await migrator.MigrateAsync(PreviousMigration);

                Assert.Equal(before, await ReadExistingTables(context));
                Assert.Empty(await ReadNewTables(context));
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        [PostgresFact]
        public async Task DeletingSkillOrExperience_OnRealDatabase_CascadesAsSpecified()
        {
            await using var context = CreateNpgsqlContext(NewDatabaseConnectionString());

            try
            {
                await context.Database.MigrateAsync();
                await context.Database.ExecuteSqlRawAsync(
                    "INSERT INTO \"Skills\" (\"Id\", \"Name\", \"Stars\", \"YearsExperience\") OVERRIDING SYSTEM VALUE " +
                    "VALUES (10, 'React', 5, 4), (11, 'Node.js', 4, 3);" +
                    "INSERT INTO \"Experiences\" (\"Id\", \"Company\", \"Role\", \"RoleBr\", \"StartDate\") OVERRIDING SYSTEM VALUE " +
                    "VALUES (1, 'Acme', 'Engineer', 'Engenheiro', DATE '2023-08-01'), (2, 'Beta', 'Engineer', 'Engenheiro', DATE '2022-01-01');" +
                    "INSERT INTO \"ExperienceActivities\" (\"ExperienceId\", \"Position\", \"Description\", \"DescriptionBr\") " +
                    "VALUES (1, 0, 'A', 'A'), (2, 0, 'B', 'B');" +
                    "INSERT INTO \"ExperienceSkills\" (\"ExperienceId\", \"SkillId\", \"Position\") VALUES (1, 10, 0), (1, 11, 1), (2, 10, 0);");

                await context.Database.ExecuteSqlRawAsync("DELETE FROM \"Skills\" WHERE \"Id\" = 11;");

                Assert.Equal(2, await Count(context, CountExperiences));
                Assert.Equal(2, await Count(context, CountLinks));

                await context.Database.ExecuteSqlRawAsync("DELETE FROM \"Experiences\" WHERE \"Id\" = 1;");

                Assert.Equal(1, await Count(context, CountExperiences));
                Assert.Equal(1, await Count(context, CountActivities));
                Assert.Equal(1, await Count(context, CountLinks));
                Assert.Equal(1, await Count(context, CountSkills));
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        private static async Task<int> Count(PostgreDBSettings context, string countQuery) =>
            (await context.Database.SqlQueryRaw<int>(countQuery).ToListAsync()).Single();

        private const string CountExperiences = "SELECT COUNT(*)::int AS \"Value\" FROM \"Experiences\"";
        private const string CountActivities = "SELECT COUNT(*)::int AS \"Value\" FROM \"ExperienceActivities\"";
        private const string CountLinks = "SELECT COUNT(*)::int AS \"Value\" FROM \"ExperienceSkills\"";
        private const string CountSkills = "SELECT COUNT(*)::int AS \"Value\" FROM \"Skills\"";

        private static Task<List<string>> ReadNewTables(PostgreDBSettings context) =>
            context.Database
                .SqlQueryRaw<string>(
                    "SELECT table_name AS \"Value\" FROM information_schema.tables " +
                    "WHERE table_schema = 'public' AND table_name LIKE 'Experience%' ORDER BY table_name COLLATE \"C\"")
                .ToListAsync();

        private static readonly (string Table, string Rows)[] ExistingTableRows =
        {
            ("Projects", "SELECT t::text AS \"Value\" FROM \"Projects\" t ORDER BY 1"),
            ("Skills", "SELECT t::text AS \"Value\" FROM \"Skills\" t ORDER BY 1"),
            ("ProjectSkill", "SELECT t::text AS \"Value\" FROM \"ProjectSkill\" t ORDER BY 1")
        };

        // Linhas e colunas das tabelas anteriores, para compará-las antes e depois da migration.
        private static async Task<List<string>> ReadExistingTables(PostgreDBSettings context)
        {
            var rows = new List<string>();
            foreach (var (table, rowsQuery) in ExistingTableRows)
            {
                rows.AddRange(await context.Database.SqlQueryRaw<string>(rowsQuery).ToListAsync());
                rows.AddRange(await context.Database
                    .SqlQueryRaw<string>(
                        "SELECT column_name AS \"Value\" FROM information_schema.columns " +
                        "WHERE table_schema = 'public' AND table_name = {0} ORDER BY ordinal_position", table)
                    .ToListAsync());
            }

            return rows;
        }
    }
}
