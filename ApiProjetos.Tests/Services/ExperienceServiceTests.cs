using ApiProjetos.Domains.Entities;
using ApiProjetos.Services.Experiences;
using ApiProjetos.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Tests.Services
{
    public class ExperienceServiceTests
    {
        private const int ReactId = 10;
        private const int NodeId = 11;

        private readonly string _databaseName = $"experience-service-{Guid.NewGuid()}";

        private static ExperienceService CreateService(PostgreDBSettings context) =>
            new(context, new FixedTimeProvider());

        private async Task SeedSkills()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);
            context.Skills.AddRange(
                new Skill { Id = ReactId, Name = "React", Stars = 5, YearsExperience = 4 },
                new Skill { Id = NodeId, Name = "Node.js", Stars = 4, YearsExperience = 3 });
            await context.SaveChangesAsync();
        }

        private static ExperienceActivityInputDto Activity(string en, string br) =>
            new() { Description = en, DescriptionBr = br };

        private static ExperienceInputDto ValidInput(
            string? startDate = "2023-08-15",
            string? endDate = null,
            List<ExperienceActivityInputDto?>? activities = null,
            List<int>? skillIds = null) => new()
            {
                Company = "Acme",
                Role = "Software Engineer",
                RoleBr = "Engenheiro de Software",
                StartDate = startDate,
                EndDate = endDate,
                Activities = activities ?? new List<ExperienceActivityInputDto?>
                {
                    Activity("Activity A", "Atividade A"),
                    Activity("Activity B", "Atividade B")
                },
                SkillIds = skillIds ?? new List<int> { ReactId, NodeId }
            };

        private async Task<int> InsertValid(ExperienceInputDto? input = null)
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);
            var result = await CreateService(context).Insert(input ?? ValidInput());
            Assert.True(result.Succeeded, result.ErrorMessage);
            return result.Id!.Value;
        }

        private async Task<int> CountRows()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);
            return await context.Experiences.CountAsync()
                + await context.ExperienceActivities.CountAsync()
                + await context.ExperienceSkills.CountAsync();
        }

        // C1 — leitura

        [Fact]
        public async Task GetById_ExperienceWithActivitiesAndSkills_ReturnsEverythingInOrder()
        {
            await SeedSkills();
            var id = await InsertValid(ValidInput(skillIds: new List<int> { NodeId, ReactId }));

            using var context = TestDbContextFactory.CreateInMemory(_databaseName);
            var experience = await CreateService(context).GetById(id);

            Assert.NotNull(experience);
            Assert.Equal("Acme", experience.Company);
            Assert.Null(experience.CompanyBr);
            Assert.Equal(new DateOnly(2023, 8, 1), experience.StartDate);
            Assert.Null(experience.EndDate);
            Assert.Equal(new[] { "Activity A", "Activity B" }, experience.Activities.Select(a => a.Description));
            Assert.Equal(new[] { "Atividade A", "Atividade B" }, experience.Activities.Select(a => a.DescriptionBr));
            Assert.Equal(new[] { "Node.js", "React" }, experience.Skills.Select(s => s.Name));
        }

        [Fact]
        public async Task GetAll_SeveralExperiences_ReturnsThemOrderedById()
        {
            await SeedSkills();
            var first = await InsertValid();
            var second = await InsertValid();

            using var context = TestDbContextFactory.CreateInMemory(_databaseName);
            var all = await CreateService(context).GetAll();

            Assert.Equal(new[] { first, second }, all.Select(e => e.Id));
        }

        [Fact]
        public async Task GetAll_WithoutExperiences_ReturnsEmptyList()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            Assert.Empty(await CreateService(context).GetAll());
        }

        // C2 e C3 — escrita válida

        [Fact]
        public async Task Insert_ValidInput_NormalizesDatesAndIgnoresUnknownSkillIds()
        {
            await SeedSkills();
            var id = await InsertValid(ValidInput(
                startDate: "2023-06-15", endDate: "2024-01-20", skillIds: new List<int> { ReactId, NodeId, 999 }));

            using var context = TestDbContextFactory.CreateInMemory(_databaseName);
            var experience = await CreateService(context).GetById(id);

            Assert.NotNull(experience);
            Assert.Equal(new DateOnly(2023, 6, 1), experience.StartDate);
            Assert.Equal(new DateOnly(2024, 1, 1), experience.EndDate);
            Assert.Equal(new[] { "React", "Node.js" }, experience.Skills.Select(s => s.Name));
        }

        [Fact]
        public async Task Insert_RepeatedSkillIds_KeepsFirstOccurrence()
        {
            await SeedSkills();
            var id = await InsertValid(ValidInput(skillIds: new List<int> { NodeId, ReactId, NodeId }));

            using var context = TestDbContextFactory.CreateInMemory(_databaseName);
            var experience = await CreateService(context).GetById(id);

            Assert.Equal(new[] { "Node.js", "React" }, experience!.Skills.Select(s => s.Name));
        }

        [Fact]
        public async Task Insert_WithoutOptionalFieldsAndLists_StoresNullsAndEmptyLists()
        {
            var input = new ExperienceInputDto
            {
                Company = " Acme ",
                Role = "Engineer",
                RoleBr = "Engenheiro",
                Location = "  ",
                StartDate = "2023-08-01"
            };
            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                Assert.True((await CreateService(context).Insert(input)).Succeeded);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var experience = Assert.Single(await CreateService(readContext).GetAll());
            Assert.Equal("Acme", experience.Company);
            Assert.Null(experience.CompanyBr);
            Assert.Null(experience.Location);
            Assert.Null(experience.LocationBr);
            Assert.Empty(experience.Activities);
            Assert.Empty(experience.Skills);
        }

        // C3 e C4 — validação, nada gravado

        public static TheoryData<string, ExperienceInputDto> InvalidInputs()
        {
            var longText = new string('x', 151);
            ExperienceInputDto With(Action<ExperienceInputDto> change)
            {
                var input = new ExperienceInputDto
                {
                    Company = "Acme",
                    Role = "Engineer",
                    RoleBr = "Engenheiro",
                    StartDate = "2023-08-01"
                };
                change(input);
                return input;
            }

            return new TheoryData<string, ExperienceInputDto>
            {
                { "company ausente", With(i => i.Company = " ") },
                { "role ausente", With(i => i.Role = null) },
                { "roleBr ausente", With(i => i.RoleBr = "") },
                { "company longo", With(i => i.Company = longText) },
                { "companyBr longo", With(i => i.CompanyBr = longText) },
                { "location longo", With(i => i.Location = longText) },
                { "startDate ausente", With(i => i.StartDate = null) },
                { "startDate inválido", With(i => i.StartDate = "08/2023") },
                { "startDate futuro", With(i => i.StartDate = "2026-12-01") },
                { "endDate inválido", With(i => i.EndDate = "ontem") },
                { "endDate futuro", With(i => i.EndDate = "2027-01-01") },
                { "endDate antes do início", With(i => i.EndDate = "2023-07-31") },
                { "atividade sem description", With(i => i.Activities = new() { Activity(" ", "Atividade") }) },
                { "atividade sem descriptionBr", With(i => i.Activities = new() { Activity("Activity", "") }) },
                { "atividade nula", With(i => i.Activities = new() { null! }) },
                { "atividade com 501 caracteres", With(i => i.Activities = new() { Activity(new string('x', 501), "Atividade") }) },
                { "16 atividades", With(i => i.Activities = Enumerable.Range(1, 16).Select(n => (ExperienceActivityInputDto?)Activity($"A{n}", $"B{n}")).ToList()) }
            };
        }

        [Theory]
        [MemberData(nameof(InvalidInputs))]
        public async Task Insert_InvalidInput_ReturnsMessageAndStoresNothing(string _, ExperienceInputDto input)
        {
            await SeedSkills();

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await CreateService(context).Insert(input);

                Assert.False(result.Succeeded);
                Assert.False(result.NotFound);
                Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
            }

            Assert.Equal(0, await CountRows());
        }

        [Fact]
        public async Task Insert_BoundaryLimits_AreAccepted()
        {
            var input = ValidInput(
                activities: Enumerable.Range(1, 15).Select(n => (ExperienceActivityInputDto?)Activity(new string('x', 500), $"B{n}")).ToList());
            input.Company = new string('c', 150);

            await InsertValid(input);
        }

        [Fact]
        public async Task Update_InvalidInput_ReturnsMessageAndKeepsStoredData()
        {
            await SeedSkills();
            var id = await InsertValid();

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await CreateService(context).Update(id, ValidInput(startDate: "2030-01-01"));

                Assert.False(result.Succeeded);
                Assert.False(result.NotFound);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var experience = await CreateService(readContext).GetById(id);
            Assert.Equal(new DateOnly(2023, 8, 1), experience!.StartDate);
            Assert.Equal(2, experience.Activities.Count);
        }

        // C5 — PUT

        [Fact]
        public async Task Update_NewActivitiesAndReorderedSkills_ReplacesBothLists()
        {
            await SeedSkills();
            var id = await InsertValid(); // atividades [A, B], skills [React, Node.js]

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await CreateService(context).Update(id, ValidInput(
                    activities: new() { Activity("Activity C", "Atividade C") },
                    skillIds: new() { NodeId, ReactId }));

                Assert.True(result.Succeeded, result.ErrorMessage);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var experience = await CreateService(readContext).GetById(id);
            Assert.Equal(new[] { "Activity C" }, experience!.Activities.Select(a => a.Description));
            Assert.Equal(new[] { "Node.js", "React" }, experience.Skills.Select(s => s.Name));
            Assert.Equal(1, await readContext.ExperienceActivities.CountAsync());
            Assert.Equal(2, await readContext.ExperienceSkills.CountAsync());
        }

        [Fact]
        public async Task Update_DroppingAndAddingSkills_KeepsOnlyTheRequestedOnes()
        {
            await SeedSkills();
            var id = await InsertValid(ValidInput(skillIds: new() { ReactId }));

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                Assert.True((await CreateService(context).Update(id, ValidInput(skillIds: new() { NodeId }))).Succeeded);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var experience = await CreateService(readContext).GetById(id);
            Assert.Equal(new[] { "Node.js" }, experience!.Skills.Select(s => s.Name));
        }

        [Fact]
        public async Task Update_WithoutActivitiesAndSkillIds_KeepsStoredLists()
        {
            await SeedSkills();
            var id = await InsertValid();
            var input = ValidInput();
            input.Activities = null;
            input.SkillIds = null;
            input.Company = "Acme Updated";

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                Assert.True((await CreateService(context).Update(id, input)).Succeeded);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var experience = await CreateService(readContext).GetById(id);
            Assert.Equal("Acme Updated", experience!.Company);
            Assert.Equal(2, experience.Activities.Count);
            Assert.Equal(2, experience.Skills.Count);
        }

        [Fact]
        public async Task Update_WithEmptyLists_RemovesActivitiesAndSkills()
        {
            await SeedSkills();
            var id = await InsertValid();
            var input = ValidInput(activities: new(), skillIds: new());

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                Assert.True((await CreateService(context).Update(id, input)).Succeeded);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            var experience = await CreateService(readContext).GetById(id);
            Assert.Empty(experience!.Activities);
            Assert.Empty(experience.Skills);
            Assert.Equal(0, await readContext.ExperienceActivities.CountAsync());
            Assert.Equal(0, await readContext.ExperienceSkills.CountAsync());
        }

        [Fact]
        public async Task Update_EndDateAdded_TurnsCurrentJobIntoPastOne()
        {
            await SeedSkills();
            var id = await InsertValid();

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                Assert.True((await CreateService(context).Update(id, ValidInput(endDate: "2024-03-10"))).Succeeded);
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            Assert.Equal(new DateOnly(2024, 3, 1), (await CreateService(readContext).GetById(id))!.EndDate);
        }

        // C6 — 404

        [Fact]
        public async Task GetById_UnknownId_ReturnsNull()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            Assert.Null(await CreateService(context).GetById(42));
        }

        [Fact]
        public async Task Update_UnknownId_ReturnsNotFoundAndCreatesNothing()
        {
            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                var result = await CreateService(context).Update(42, ValidInput());

                Assert.True(result.NotFound);
                Assert.False(result.Succeeded);
            }

            Assert.Equal(0, await CountRows());
        }

        [Fact]
        public async Task Delete_UnknownId_ReturnsFalse()
        {
            using var context = TestDbContextFactory.CreateInMemory(_databaseName);

            Assert.False(await CreateService(context).Delete(42));
        }

        // C7 — exclusão

        [Fact]
        public async Task Delete_ExperienceWithActivitiesAndSkills_RemovesItAndKeepsTheSkills()
        {
            await SeedSkills();
            var id = await InsertValid();
            var other = await InsertValid();

            using (var context = TestDbContextFactory.CreateInMemory(_databaseName))
            {
                Assert.True(await CreateService(context).Delete(id));
            }

            using var readContext = TestDbContextFactory.CreateInMemory(_databaseName);
            Assert.Null(await CreateService(readContext).GetById(id));
            Assert.NotNull(await CreateService(readContext).GetById(other));
            Assert.Equal(2, await readContext.ExperienceActivities.CountAsync());
            Assert.Equal(2, await readContext.ExperienceSkills.CountAsync());
            Assert.Equal(2, await readContext.Skills.CountAsync());
        }

        // C8 — sobreposição e mesma empresa

        [Fact]
        public async Task Insert_OverlappingPeriodsAndSameCompany_AreAllAccepted()
        {
            await SeedSkills();
            await InsertValid(ValidInput(startDate: "2023-06-01", endDate: "2024-01-01"));
            await InsertValid(ValidInput(startDate: "2021-01-01", endDate: "2024-01-01"));
            await InsertValid(ValidInput(startDate: "2023-08-01"));
            await InsertValid(ValidInput(startDate: "2020-01-01", endDate: "2021-01-01"));

            using var context = TestDbContextFactory.CreateInMemory(_databaseName);
            Assert.Equal(4, (await CreateService(context).GetAll()).Count);
        }
    }
}
