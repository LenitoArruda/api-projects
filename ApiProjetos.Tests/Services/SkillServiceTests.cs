using ApiProjetos.Domains.Entities;
using ApiProjetos.Services.Skills;
using ApiProjetos.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Tests.Services
{
    public class SkillServiceTests
    {
        private readonly string _databaseName = $"skill-service-{Guid.NewGuid()}";

        private static SkillInputDto ValidInput(List<string>? capabilities = null, List<string>? capabilitiesBr = null) => new()
        {
            Name = "React",
            Description = "Library",
            DescriptionBr = "Biblioteca",
            Stars = 5,
            YearsExperience = 4,
            UrlImg = "https://example.com/react.png",
            Capabilities = capabilities,
            CapabilitiesBr = capabilitiesBr
        };

        private static List<string> Items(int count, int length = 10) =>
            Enumerable.Range(0, count).Select(i => new string((char)('a' + i % 26), length)).ToList();

        [Fact]
        public async Task Insert_WithCapabilities_StoresTrimmedItemsInOrder()
        {
            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await new SkillService(context).Insert(ValidInput(
                    new List<string> { " Build UIs ", "Write hooks", "Test components" },
                    new List<string> { "Construir UIs", "Escrever hooks", "Testar componentes" }));

                Assert.True(result.Succeeded);
                Assert.NotNull(result.Id);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var skill = await readContext.Skills.SingleAsync();
            Assert.Equal(new[] { "Build UIs", "Write hooks", "Test components" }, skill.Capabilities);
            Assert.Equal(new[] { "Construir UIs", "Escrever hooks", "Testar componentes" }, skill.CapabilitiesBr);
            Assert.Equal("React", skill.Name);
        }

        [Fact]
        public async Task Insert_WithoutCapabilities_StoresEmptyLists()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            var result = await new SkillService(context).Insert(ValidInput());

            Assert.True(result.Succeeded);
            var skill = await context.Skills.SingleAsync();
            Assert.Empty(skill.Capabilities);
            Assert.Empty(skill.CapabilitiesBr);
        }

        [Fact]
        public async Task Insert_FifteenItemsWith150Characters_IsAccepted()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            var result = await new SkillService(context).Insert(ValidInput(Items(15, 150), Items(15, 150)));

            Assert.True(result.Succeeded);
            var skill = await context.Skills.SingleAsync();
            Assert.Equal(15, skill.Capabilities.Count);
            Assert.Equal(15, skill.CapabilitiesBr.Count);
        }

        private static (List<string>? En, List<string>? Br) InvalidCapabilities(string invalidCase) => invalidCase switch
        {
            "tooManyEn" => (Items(16), null),
            "tooManyBr" => (null, Items(16)),
            "emptyEn" => (new List<string> { "Valid", "" }, null),
            "blankBr" => (null, new List<string> { "   " }),
            "tooLongEn" => (Items(1, 151), null),
            "tooLongBr" => (null, Items(1, 151)),
            _ => throw new ArgumentOutOfRangeException(nameof(invalidCase))
        };

        [Theory]
        [InlineData("tooManyEn", "O campo capabilities aceita no máximo 15 itens.")]
        [InlineData("tooManyBr", "O campo capabilitiesBr aceita no máximo 15 itens.")]
        [InlineData("emptyEn", "O campo capabilities não pode conter itens vazios.")]
        [InlineData("blankBr", "O campo capabilitiesBr não pode conter itens vazios.")]
        [InlineData("tooLongEn", "Cada item de capabilities deve ter no máximo 150 caracteres.")]
        [InlineData("tooLongBr", "Cada item de capabilitiesBr deve ter no máximo 150 caracteres.")]
        public async Task Insert_InvalidCapabilities_ReturnsMessageAndSavesNothing(
            string invalidCase, string expectedMessage)
        {
            var (capabilities, capabilitiesBr) = InvalidCapabilities(invalidCase);
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            var result = await new SkillService(context).Insert(ValidInput(capabilities, capabilitiesBr));

            Assert.False(result.Succeeded);
            Assert.False(result.NotFound);
            Assert.Equal(expectedMessage, result.ErrorMessage);
            Assert.Equal(0, await context.Skills.CountAsync());
        }

        [Theory]
        [InlineData("tooManyEn", "O campo capabilities aceita no máximo 15 itens.")]
        [InlineData("tooManyBr", "O campo capabilitiesBr aceita no máximo 15 itens.")]
        [InlineData("emptyEn", "O campo capabilities não pode conter itens vazios.")]
        [InlineData("blankBr", "O campo capabilitiesBr não pode conter itens vazios.")]
        [InlineData("tooLongEn", "Cada item de capabilities deve ter no máximo 150 caracteres.")]
        [InlineData("tooLongBr", "Cada item de capabilitiesBr deve ter no máximo 150 caracteres.")]
        public async Task Update_InvalidCapabilities_ReturnsMessageAndKeepsStoredValues(
            string invalidCase, string expectedMessage)
        {
            var (capabilities, capabilitiesBr) = InvalidCapabilities(invalidCase);
            int id;
            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var created = await new SkillService(context).Insert(ValidInput(new List<string> { "Original" }));
                id = created.Id!.Value;
            }

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var input = ValidInput(capabilities, capabilitiesBr);
                input.Name = "Changed";

                var result = await new SkillService(context).Update(id, input);

                Assert.Equal(expectedMessage, result.ErrorMessage);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var skill = await readContext.Skills.SingleAsync();
            Assert.Equal("React", skill.Name);
            Assert.Equal(new[] { "Original" }, skill.Capabilities);
        }

        [Fact]
        public async Task Update_ValidCapabilities_ReplacesLists()
        {
            int id;
            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                id = (await new SkillService(context).Insert(ValidInput(new List<string> { "Old" }))).Id!.Value;
            }

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await new SkillService(context).Update(id, ValidInput(
                    new List<string> { "New 1", "New 2" }, new List<string> { "Novo 1" }));

                Assert.True(result.Succeeded);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var skill = await readContext.Skills.SingleAsync();
            Assert.Equal(new[] { "New 1", "New 2" }, skill.Capabilities);
            Assert.Equal(new[] { "Novo 1" }, skill.CapabilitiesBr);
        }

        [Fact]
        public async Task Update_UnknownSkill_ReturnsNotFound()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            var result = await new SkillService(context).Update(999, ValidInput());

            Assert.True(result.NotFound);
            Assert.False(result.Succeeded);
        }

        [Fact]
        public async Task GetById_SkillLinkedToTwoProjects_ReturnsCapabilitiesInOrderAndProjectsWithUsage()
        {
            int skillId;
            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var skill = new Skill
                {
                    Name = "React",
                    Capabilities = new List<string> { "C", "A", "B" },
                    CapabilitiesBr = new List<string> { "Cê", "Á", "Bê" }
                };
                var withUsage = new Project
                {
                    Id = 5,
                    Name = "Portfolio",
                    ShortDescription = "Website",
                    ShortDescriptionBr = "Site",
                    StartDate = new DateOnly(2024, 3, 1),
                    EndDate = new DateOnly(2024, 6, 1),
                    AiUsage = "assisted"
                };
                var withoutUsage = new Project { Id = 2, Name = "Legacy" };
                context.AddRange(skill, withUsage, withoutUsage);
                context.ProjectSkills.Add(new ProjectSkill { Project = withUsage, Skill = skill, Usage = "Built the UI", UsageBr = "Construiu a UI" });
                context.ProjectSkills.Add(new ProjectSkill { Project = withoutUsage, Skill = skill });
                await context.SaveChangesAsync();
                skillId = skill.Id;
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var output = await new SkillService(readContext).GetById(skillId);

            Assert.NotNull(output);
            Assert.Equal(new[] { "C", "A", "B" }, output.Capabilities);
            Assert.Equal(new[] { "Cê", "Á", "Bê" }, output.CapabilitiesBr);
            Assert.Equal(new[] { 2, 5 }, output.Projects.Select(p => p.Id).ToArray());

            var legacy = output.Projects[0];
            Assert.Null(legacy.Usage);
            Assert.Null(legacy.UsageBr);
            Assert.Equal("none", legacy.AiUsage);

            var portfolio = output.Projects[1];
            Assert.Equal("Portfolio", portfolio.Name);
            Assert.Equal("Website", portfolio.ShortDescription);
            Assert.Equal("Site", portfolio.ShortDescriptionBr);
            Assert.Equal(new DateOnly(2024, 3, 1), portfolio.StartDate);
            Assert.Equal(new DateOnly(2024, 6, 1), portfolio.EndDate);
            Assert.Equal("assisted", portfolio.AiUsage);
            Assert.Equal("Built the UI", portfolio.Usage);
            Assert.Equal("Construiu a UI", portfolio.UsageBr);
        }

        [Fact]
        public async Task GetAll_SkillWithoutCapabilitiesOrProjects_ReturnsEmptyLists()
        {
            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                context.Skills.Add(new Skill { Name = "Git" });
                await context.SaveChangesAsync();
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var skill = Assert.Single(await new SkillService(readContext).GetAll());

            Assert.NotNull(skill.Capabilities);
            Assert.Empty(skill.Capabilities);
            Assert.NotNull(skill.CapabilitiesBr);
            Assert.Empty(skill.CapabilitiesBr);
            Assert.NotNull(skill.Projects);
            Assert.Empty(skill.Projects);
        }

        [Fact]
        public async Task GetById_UnknownSkill_ReturnsNull()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            Assert.Null(await new SkillService(context).GetById(999));
        }
    }
}
