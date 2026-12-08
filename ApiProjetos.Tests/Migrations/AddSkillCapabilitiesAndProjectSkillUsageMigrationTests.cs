using ApiProjetos.Migrations;
using ApiProjetos.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;

namespace ApiProjetos.Tests.Migrations
{
    public class AddSkillCapabilitiesAndProjectSkillUsageMigrationTests
    {
        private const string PreviousMigration = "20261129120000_AddProjectDatesAndAiUsage";
        private const string NewMigration = "20261129130000_AddSkillCapabilitiesAndProjectSkillUsage";

        private static PostgreDBSettings CreateNpgsqlContext(string connectionString)
        {
            var options = new DbContextOptionsBuilder<PostgreDBSettings>()
                .UseNpgsql(connectionString)
                .Options;

            return new PostgreDBSettings(options);
        }

        [Fact]
        public void Up_OnlyAddsColumns_KeepingTheJoinTable()
        {
            var operations = new AddSkillCapabilitiesAndProjectSkillUsage().UpOperations;

            Assert.All(operations, o => Assert.IsType<AddColumnOperation>(o));
            var added = operations.Cast<AddColumnOperation>().ToDictionary(o => o.Name);
            Assert.Equal(4, added.Count);

            foreach (var name in new[] { "Capabilities", "CapabilitiesBr" })
            {
                Assert.Equal("Skills", added[name].Table);
                Assert.Equal("text[]", added[name].ColumnType);
                Assert.False(added[name].IsNullable);
                Assert.Equal("ARRAY[]::text[]", added[name].DefaultValueSql);
            }

            foreach (var name in new[] { "Usage", "UsageBr" })
            {
                Assert.Equal("ProjectSkill", added[name].Table);
                Assert.Equal("text", added[name].ColumnType);
                Assert.True(added[name].IsNullable);
            }
        }

        [Fact]
        public void Down_DropsOnlyTheFourColumns()
        {
            var operations = new AddSkillCapabilitiesAndProjectSkillUsage().DownOperations;

            Assert.All(operations, o => Assert.IsType<DropColumnOperation>(o));
            var dropped = operations.Cast<DropColumnOperation>()
                .Select(o => $"{o.Table}.{o.Name}")
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(
                new[] { "ProjectSkill.Usage", "ProjectSkill.UsageBr", "Skills.Capabilities", "Skills.CapabilitiesBr" },
                dropped);
        }

        [Fact]
        public void Snapshot_MatchesCurrentModel_AndMigrationIsRegisteredAfterPreviousOne()
        {
            using var context = CreateNpgsqlContext("Host=localhost;Database=model_check");

            Assert.False(context.Database.HasPendingModelChanges());
            var migrations = context.Database.GetMigrations().ToList();
            Assert.True(migrations.IndexOf(NewMigration) > migrations.IndexOf(PreviousMigration));
        }

        [Fact]
        public void Model_MapsJoinEntityToExistingTableAndColumns()
        {
            using var context = CreateNpgsqlContext("Host=localhost;Database=model_check");

            var entity = context.Model.FindEntityType(typeof(ApiProjetos.Domains.Entities.ProjectSkill));
            Assert.NotNull(entity);
            Assert.Equal("ProjectSkill", entity.GetTableName());
            Assert.Equal("ProjectsId", entity.FindProperty("ProjectId")!.GetColumnName());
            Assert.Equal("SkillsId", entity.FindProperty("SkillId")!.GetColumnName());
            Assert.Equal("PK_ProjectSkill", entity.FindPrimaryKey()!.GetName());
            Assert.Equal(
                new[] { "FK_ProjectSkill_Projects_ProjectsId", "FK_ProjectSkill_Skills_SkillsId" },
                entity.GetForeignKeys().Select(fk => fk.GetConstraintName()).OrderBy(n => n, StringComparer.Ordinal).ToArray());
            Assert.Equal("IX_ProjectSkill_SkillsId", Assert.Single(entity.GetIndexes()).GetDatabaseName());
        }

        [PostgresFact]
        public async Task UpAndDown_OnDatabaseWithLinks_PreservesAllLinks()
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
                    "INSERT INTO \"Projects\" (\"Id\", \"Name\") OVERRIDING SYSTEM VALUE VALUES (5, 'Portfolio'), (6, 'Legacy');" +
                    "INSERT INTO \"Skills\" (\"Id\", \"Name\", \"Stars\", \"YearsExperience\") OVERRIDING SYSTEM VALUE " +
                    "VALUES (10, 'React', 5, 4), (11, 'Node.js', 4, 3);" +
                    "INSERT INTO \"ProjectSkill\" (\"ProjectsId\", \"SkillsId\") VALUES (5, 10), (5, 11), (6, 10);");
                var linksBefore = await ReadLinks(context);

                await migrator.MigrateAsync(NewMigration);

                Assert.Equal(linksBefore, await ReadLinks(context));
                var skills = await context.Skills.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
                Assert.All(skills, s => Assert.Empty(s.Capabilities));
                Assert.All(skills, s => Assert.Empty(s.CapabilitiesBr));
                var links = await context.ProjectSkills.AsNoTracking().ToListAsync();
                Assert.Equal(3, links.Count);
                Assert.All(links, l => Assert.Null(l.Usage));

                await context.Database.ExecuteSqlRawAsync(
                    "UPDATE \"ProjectSkill\" SET \"Usage\" = 'Built the UI' WHERE \"ProjectsId\" = 5 AND \"SkillsId\" = 10;" +
                    "UPDATE \"Skills\" SET \"Capabilities\" = ARRAY['Build UIs'] WHERE \"Id\" = 10;");

                await migrator.MigrateAsync(PreviousMigration);

                Assert.Equal(linksBefore, await ReadLinks(context));
                var skillColumns = await ReadColumns(context, "Skills");
                Assert.DoesNotContain("Capabilities", skillColumns);
                Assert.DoesNotContain("CapabilitiesBr", skillColumns);
                var joinColumns = await ReadColumns(context, "ProjectSkill");
                Assert.DoesNotContain("Usage", joinColumns);
                Assert.DoesNotContain("UsageBr", joinColumns);
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        private static Task<List<string>> ReadLinks(PostgreDBSettings context) =>
            context.Database
                .SqlQueryRaw<string>(
                    "SELECT \"ProjectsId\"::text || '-' || \"SkillsId\"::text AS \"Value\" FROM \"ProjectSkill\" " +
                    "ORDER BY \"ProjectsId\", \"SkillsId\"")
                .ToListAsync();

        private static Task<List<string>> ReadColumns(PostgreDBSettings context, string table) =>
            context.Database
                .SqlQueryRaw<string>(
                    "SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_name = {0}", table)
                .ToListAsync();
    }
}
