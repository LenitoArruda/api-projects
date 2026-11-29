using ApiProjetos.Domains.Entities;
using ApiProjetos.Services.Projects;
using ApiProjetos.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Tests.Services
{
    public class ProjectSkillUsageTests
    {
        private const int ProjectId = 5;
        private const int ReactId = 10;
        private const int NodeId = 11;
        private const int UnlinkedSkillId = 12;

        private readonly string _databaseName = $"project-skill-usage-{Guid.NewGuid()}";

        private static ProjectService CreateService(PostgreDBSettings context) =>
            new(context, new FixedTimeProvider());

        private async Task SeedProjectWithReactAndNode(string? reactUsage = null, string? reactUsageBr = null)
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);
            var project = new Project { Id = ProjectId, Name = "Portfolio", AiUsage = "assisted", StartDate = new DateOnly(2024, 3, 1) };
            var react = new Skill { Id = ReactId, Name = "React" };
            var node = new Skill { Id = NodeId, Name = "Node.js" };
            var unlinked = new Skill { Id = UnlinkedSkillId, Name = "Git" };
            context.AddRange(project, react, node, unlinked);
            context.ProjectSkills.Add(new ProjectSkill { Project = project, Skill = react, Usage = reactUsage, UsageBr = reactUsageBr });
            context.ProjectSkills.Add(new ProjectSkill { Project = project, Skill = node });
            await context.SaveChangesAsync();
        }

        private async Task<ProjectSkill?> ReadLink(int projectId, int skillId)
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);
            return await context.ProjectSkills.AsNoTracking()
                .SingleOrDefaultAsync(ps => ps.ProjectId == projectId && ps.SkillId == skillId);
        }

        [Fact]
        public async Task UpdateSkillUsage_ValidTexts_StoresTrimmedUsage()
        {
            await SeedProjectWithReactAndNode();

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await CreateService(context).UpdateSkillUsage(ProjectId, ReactId,
                    new ProjectSkillUsageInputDto { Usage = " Built the UI ", UsageBr = "Construiu a UI" });

                Assert.True(result.Succeeded);
            }

            var link = await ReadLink(ProjectId, ReactId);
            Assert.NotNull(link);
            Assert.Equal("Built the UI", link.Usage);
            Assert.Equal("Construiu a UI", link.UsageBr);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public async Task UpdateSkillUsage_EmptyEnglishUsage_ClearsOnlyEnglish(string? usage)
        {
            await SeedProjectWithReactAndNode("Built the UI", "Construiu a UI");

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await CreateService(context).UpdateSkillUsage(ProjectId, ReactId,
                    new ProjectSkillUsageInputDto { Usage = usage, UsageBr = "Construiu a UI" });

                Assert.True(result.Succeeded);
            }

            var link = await ReadLink(ProjectId, ReactId);
            Assert.NotNull(link);
            Assert.Null(link.Usage);
            Assert.Equal("Construiu a UI", link.UsageBr);
        }

        [Fact]
        public async Task UpdateSkillUsage_500Characters_IsAccepted()
        {
            await SeedProjectWithReactAndNode();
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            var result = await CreateService(context).UpdateSkillUsage(ProjectId, ReactId,
                new ProjectSkillUsageInputDto { Usage = new string('a', 500), UsageBr = new string('b', 500) });

            Assert.True(result.Succeeded);
        }

        [Theory]
        [InlineData(501, 0, "O campo usage deve ter no máximo 500 caracteres.")]
        [InlineData(0, 501, "O campo usageBr deve ter no máximo 500 caracteres.")]
        public async Task UpdateSkillUsage_TextAboveLimit_ReturnsMessageAndSavesNothing(
            int usageLength, int usageBrLength, string expectedMessage)
        {
            await SeedProjectWithReactAndNode("Original", "Original BR");

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await CreateService(context).UpdateSkillUsage(ProjectId, ReactId,
                    new ProjectSkillUsageInputDto { Usage = new string('a', usageLength), UsageBr = new string('b', usageBrLength) });

                Assert.False(result.Succeeded);
                Assert.False(result.NotFound);
                Assert.Equal(expectedMessage, result.ErrorMessage);
            }

            var link = await ReadLink(ProjectId, ReactId);
            Assert.NotNull(link);
            Assert.Equal("Original", link.Usage);
            Assert.Equal("Original BR", link.UsageBr);
        }

        [Theory]
        [InlineData(999, ReactId)]
        [InlineData(ProjectId, 999)]
        [InlineData(ProjectId, UnlinkedSkillId)]
        public async Task UpdateSkillUsage_MissingProjectSkillOrLink_ReturnsNotFoundAndCreatesNothing(int projectId, int skillId)
        {
            await SeedProjectWithReactAndNode();

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await CreateService(context).UpdateSkillUsage(projectId, skillId,
                    new ProjectSkillUsageInputDto { Usage = "Usage", UsageBr = "Uso" });

                Assert.True(result.NotFound);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            Assert.Equal(2, await readContext.ProjectSkills.CountAsync());
        }

        [Fact]
        public async Task Update_SkillIdsKeepingOnlyReact_PreservesReactUsageAndUnlinksNode()
        {
            await SeedProjectWithReactAndNode("Built the UI", "Construiu a UI");

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await CreateService(context).Update(ProjectId, new ProjectInputDto
                {
                    Name = "Portfolio",
                    StartDate = "2024-03-01",
                    AiUsage = "assisted",
                    SkillIds = new List<int> { ReactId }
                });

                Assert.True(result.Succeeded);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var link = Assert.Single(await readContext.ProjectSkills.AsNoTracking().ToListAsync());
            Assert.Equal(ReactId, link.SkillId);
            Assert.Equal("Built the UI", link.Usage);
            Assert.Equal("Construiu a UI", link.UsageBr);
            Assert.Equal(3, await readContext.Skills.CountAsync());
        }

        [Fact]
        public async Task Update_SkillIdsAddingSkill_CreatesLinkWithoutUsageAndKeepsExistingUsage()
        {
            await SeedProjectWithReactAndNode("Built the UI", "Construiu a UI");

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await CreateService(context).Update(ProjectId, new ProjectInputDto
                {
                    Name = "Portfolio",
                    StartDate = "2024-03-01",
                    AiUsage = "assisted",
                    SkillIds = new List<int> { ReactId, NodeId, UnlinkedSkillId }
                });

                Assert.True(result.Succeeded);
            }

            var react = await ReadLink(ProjectId, ReactId);
            var added = await ReadLink(ProjectId, UnlinkedSkillId);
            Assert.NotNull(react);
            Assert.Equal("Built the UI", react.Usage);
            Assert.NotNull(added);
            Assert.Null(added.Usage);
            Assert.Null(added.UsageBr);
        }
    }
}
