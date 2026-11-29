using ApiProjetos.Domains.Entities;
using ApiProjetos.Services.Projects;
using ApiProjetos.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Tests.Services
{
    public class ProjectServiceTests
    {
        private readonly string _databaseName = $"project-service-{Guid.NewGuid()}";

        private ProjectService CreateService(PostgreDBSettings context) =>
            new(context, new FixedTimeProvider());

        private static ProjectInputDto ValidInput(
            string? startDate = "2024-03-15",
            string? endDate = null,
            string? aiUsage = "assisted") => new()
            {
                Name = "Portfolio",
                Description = "Personal website",
                DescriptionBr = "Site pessoal",
                ShortDescription = "Website",
                ShortDescriptionBr = "Site",
                StartDate = startDate,
                EndDate = endDate,
                AiUsage = aiUsage
            };

        [Fact]
        public async Task Insert_ValidInput_NormalizesDayAndLowercasesAiUsage()
        {
            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await CreateService(context).Insert(ValidInput(aiUsage: "Generated"));

                Assert.True(result.Succeeded);
                Assert.NotNull(result.Id);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var project = await readContext.Projects.SingleAsync();
            Assert.Equal(new DateOnly(2024, 3, 1), project.StartDate);
            Assert.Null(project.EndDate);
            Assert.Equal("generated", project.AiUsage);
            Assert.Equal("Portfolio", project.Name);
        }

        [Fact]
        public async Task Insert_EndDateInSameMonthAsStartDate_IsAccepted()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            var result = await CreateService(context).Insert(ValidInput(startDate: "2024-03-20", endDate: "2024-03-02"));

            Assert.True(result.Succeeded);
            var project = await context.Projects.SingleAsync();
            Assert.Equal(new DateOnly(2024, 3, 1), project.StartDate);
            Assert.Equal(new DateOnly(2024, 3, 1), project.EndDate);
        }

        [Fact]
        public async Task Insert_DatesInCurrentMonth_AreAccepted()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            var result = await CreateService(context).Insert(ValidInput(startDate: "2026-11-30", endDate: "2026-11-30"));

            Assert.True(result.Succeeded);
            var project = await context.Projects.SingleAsync();
            Assert.Equal(new DateOnly(2026, 11, 1), project.StartDate);
            Assert.Equal(new DateOnly(2026, 11, 1), project.EndDate);
        }

        [Theory]
        [InlineData("none")]
        [InlineData("ASSISTED")]
        [InlineData(" generated ")]
        public async Task Insert_AllowedAiUsageInAnyCase_IsStoredLowercase(string aiUsage)
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            var result = await CreateService(context).Insert(ValidInput(aiUsage: aiUsage));

            Assert.True(result.Succeeded);
            var project = await context.Projects.SingleAsync();
            Assert.Equal(aiUsage.Trim().ToLowerInvariant(), project.AiUsage);
        }

        [Theory]
        [InlineData(null, null, "assisted", "O campo startDate é obrigatório.")]
        [InlineData("", null, "assisted", "O campo startDate é obrigatório.")]
        [InlineData("2024-03", null, "assisted", "O campo startDate deve estar no formato AAAA-MM-DD.")]
        [InlineData("15/03/2024", null, "assisted", "O campo startDate deve estar no formato AAAA-MM-DD.")]
        [InlineData("2024-03-15", "2024-13-01", "assisted", "O campo endDate deve estar no formato AAAA-MM-DD.")]
        [InlineData("2026-12-01", null, "assisted", "O campo startDate não pode ser posterior ao mês atual.")]
        [InlineData("2024-03-15", "2026-12-01", "assisted", "O campo endDate não pode ser posterior ao mês atual.")]
        [InlineData("2024-03-15", "2024-02-28", "assisted", "O campo endDate não pode ser anterior ao startDate.")]
        [InlineData("2024-03-15", null, null, "O campo aiUsage é obrigatório.")]
        [InlineData("2024-03-15", null, " ", "O campo aiUsage é obrigatório.")]
        [InlineData("2024-03-15", null, "partial", "O campo aiUsage deve ser none, assisted ou generated.")]
        public async Task Insert_InvalidInput_ReturnsMessageAndSavesNothing(
            string? startDate, string? endDate, string? aiUsage, string expectedMessage)
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            var result = await CreateService(context).Insert(ValidInput(startDate, endDate, aiUsage));

            Assert.False(result.Succeeded);
            Assert.Equal(expectedMessage, result.ErrorMessage);
            Assert.Null(result.Id);
            Assert.Equal(0, await context.Projects.CountAsync());
        }

        [Fact]
        public async Task Update_ValidInput_NormalizesAndStoresFields()
        {
            int id;
            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var created = await CreateService(context).Insert(ValidInput());
                id = created.Id!.Value;
            }

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await CreateService(context)
                    .Update(id, ValidInput(startDate: "2024-03-10", endDate: "2024-06-25", aiUsage: "None"));

                Assert.True(result.Succeeded);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var project = await readContext.Projects.SingleAsync();
            Assert.Equal(new DateOnly(2024, 3, 1), project.StartDate);
            Assert.Equal(new DateOnly(2024, 6, 1), project.EndDate);
            Assert.Equal("none", project.AiUsage);
        }

        [Fact]
        public async Task Update_InvalidInput_ReturnsMessageAndKeepsStoredValues()
        {
            int id;
            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var created = await CreateService(context).Insert(ValidInput(endDate: "2024-06-01"));
                id = created.Id!.Value;
            }

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var invalid = ValidInput(endDate: "2024-01-01");
                invalid.Name = "Changed";

                var result = await CreateService(context).Update(id, invalid);

                Assert.False(result.Succeeded);
                Assert.False(result.NotFound);
                Assert.Equal("O campo endDate não pode ser anterior ao startDate.", result.ErrorMessage);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var project = await readContext.Projects.SingleAsync();
            Assert.Equal("Portfolio", project.Name);
            Assert.Equal(new DateOnly(2024, 6, 1), project.EndDate);
        }

        [Fact]
        public async Task Update_UnknownProject_ReturnsNotFound()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            var result = await CreateService(context).Update(999, ValidInput());

            Assert.True(result.NotFound);
            Assert.False(result.Succeeded);
        }

        [Fact]
        public async Task GetById_ProjectWithDates_ReturnsMonthDatesAndAiUsage()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);
            var service = CreateService(context);
            var created = await service.Insert(ValidInput(startDate: "2024-03-01", endDate: "2024-06-01", aiUsage: "assisted"));

            var project = await service.GetById(created.Id!.Value);

            Assert.NotNull(project);
            Assert.Equal(new DateOnly(2024, 3, 1), project!.StartDate);
            Assert.Equal(new DateOnly(2024, 6, 1), project.EndDate);
            Assert.Equal("assisted", project.AiUsage);
        }

        [Fact]
        public async Task GetAll_LegacyProjectWithoutDates_ReturnsNullDatesAndNone()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);
            context.Projects.Add(new Project { Name = "Legacy" });
            await context.SaveChangesAsync();

            var projects = await CreateService(context).GetAll();

            var legacy = Assert.Single(projects);
            Assert.Null(legacy.StartDate);
            Assert.Null(legacy.EndDate);
            Assert.Equal("none", legacy.AiUsage);
        }

        [Fact]
        public async Task GetAll_ProjectsWithDifferentDates_KeepsInsertionOrder()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);
            var service = CreateService(context);
            await service.Insert(ValidInput(startDate: "2025-01-01"));
            await service.Insert(ValidInput(startDate: "2020-01-01"));
            await service.Insert(ValidInput(startDate: "2023-01-01"));

            var projects = await service.GetAll();

            Assert.Equal(
                new DateOnly?[] { new(2025, 1, 1), new(2020, 1, 1), new(2023, 1, 1) },
                projects.Select(p => p.StartDate).ToArray());
        }
    }
}
