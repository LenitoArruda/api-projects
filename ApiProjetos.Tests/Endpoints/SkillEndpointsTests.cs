using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApiProjetos.Domains.Entities;
using ApiProjetos.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Tests.Endpoints
{
    public class SkillEndpointsTests
    {
        private const int PortfolioId = 5;
        private const int LegacyId = 6;
        private const int ReactId = 10;
        private const int NodeId = 11;

        private static async Task SeedReactWithTwoProjects(ApiFactory factory)
        {
            await factory.WithDbContext(async context =>
            {
                var react = new Skill
                {
                    Id = ReactId,
                    Name = "React",
                    Capabilities = new List<string> { "Build UIs", "Write hooks", "Test components" },
                    CapabilitiesBr = new List<string> { "Construir UIs", "Escrever hooks", "Testar componentes" }
                };
                var node = new Skill { Id = NodeId, Name = "Node.js" };
                var portfolio = new Project
                {
                    Id = PortfolioId,
                    Name = "Portfolio",
                    ShortDescription = "Website",
                    ShortDescriptionBr = "Site",
                    StartDate = new DateOnly(2024, 3, 1),
                    AiUsage = "assisted"
                };
                var legacy = new Project { Id = LegacyId, Name = "Legacy" };
                context.AddRange(react, node, portfolio, legacy);
                context.ProjectSkills.AddRange(
                    new ProjectSkill { Project = portfolio, Skill = react, Usage = "Built the UI", UsageBr = "Construiu a UI" },
                    new ProjectSkill { Project = portfolio, Skill = node },
                    new ProjectSkill { Project = legacy, Skill = react });
                return await context.SaveChangesAsync();
            });
        }

        private static object SkillBody(object? capabilities = null, object? capabilitiesBr = null) => new
        {
            name = "React",
            description = "Library",
            descriptionBr = "Biblioteca",
            stars = 5,
            yearsExperience = 4,
            urlImg = "https://example.com/react.png",
            capabilities,
            capabilitiesBr
        };

        private static object ProjectBody(params int[] skillIds) => new
        {
            name = "Portfolio",
            startDate = "2024-03-01",
            aiUsage = "assisted",
            skillIds
        };

        [Fact]
        public async Task GetById_SkillWithCapabilitiesAndTwoProjects_ReturnsCapabilitiesInOrderAndProjectsWithoutNestedSkills()
        {
            using var factory = new ApiFactory();
            await SeedReactWithTwoProjects(factory);
            var client = factory.CreateSignedClient();

            var response = await client.GetAsync($"/skills/{ReactId}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(
                new[] { "Build UIs", "Write hooks", "Test components" },
                json.GetProperty("capabilities").EnumerateArray().Select(e => e.GetString()).ToArray());
            Assert.Equal(
                new[] { "Construir UIs", "Escrever hooks", "Testar componentes" },
                json.GetProperty("capabilitiesBr").EnumerateArray().Select(e => e.GetString()).ToArray());

            var projects = json.GetProperty("projects").EnumerateArray().ToList();
            Assert.Equal(2, projects.Count);

            var portfolio = projects[0];
            Assert.Equal(PortfolioId, portfolio.GetProperty("id").GetInt32());
            Assert.Equal("Portfolio", portfolio.GetProperty("name").GetString());
            Assert.Equal("Website", portfolio.GetProperty("shortDescription").GetString());
            Assert.Equal("Site", portfolio.GetProperty("shortDescriptionBr").GetString());
            Assert.Equal("2024-03-01", portfolio.GetProperty("startDate").GetString());
            Assert.Equal(JsonValueKind.Null, portfolio.GetProperty("endDate").ValueKind);
            Assert.Equal("assisted", portfolio.GetProperty("aiUsage").GetString());
            Assert.Equal("Built the UI", portfolio.GetProperty("usage").GetString());
            Assert.Equal("Construiu a UI", portfolio.GetProperty("usageBr").GetString());

            var legacy = projects[1];
            Assert.Equal(LegacyId, legacy.GetProperty("id").GetInt32());
            Assert.Equal(JsonValueKind.Null, legacy.GetProperty("usage").ValueKind);
            Assert.Equal(JsonValueKind.Null, legacy.GetProperty("usageBr").ValueKind);

            Assert.All(projects, p => Assert.False(p.TryGetProperty("skills", out _)));
        }

        [Fact]
        public async Task GetAll_SkillWithoutCapabilitiesOrProjects_ReturnsEmptyListsNotNull()
        {
            using var factory = new ApiFactory();
            await factory.WithDbContext(async context =>
            {
                context.Skills.Add(new Skill { Name = "Git" });
                return await context.SaveChangesAsync();
            });
            var client = factory.CreateSignedClient();

            var response = await client.GetAsync("/skills");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var skill = Assert.Single((await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());
            Assert.Equal(JsonValueKind.Array, skill.GetProperty("capabilities").ValueKind);
            Assert.Empty(skill.GetProperty("capabilities").EnumerateArray());
            Assert.Equal(JsonValueKind.Array, skill.GetProperty("capabilitiesBr").ValueKind);
            Assert.Empty(skill.GetProperty("capabilitiesBr").EnumerateArray());
            Assert.Equal(JsonValueKind.Array, skill.GetProperty("projects").ValueKind);
            Assert.Empty(skill.GetProperty("projects").EnumerateArray());
            Assert.Equal("Git", skill.GetProperty("name").GetString());
        }

        [Fact]
        public async Task Post_SkillWithCapabilities_Returns201AndReadsThemBack()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();

            var response = await client.PostAsJsonAsync("/skills", SkillBody(new[] { "Build UIs" }, new[] { "Construir UIs" }));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
            var read = await client.GetFromJsonAsync<JsonElement>($"/skills/{id}");
            Assert.Equal("Build UIs", read.GetProperty("capabilities")[0].GetString());
            Assert.Equal("Construir UIs", read.GetProperty("capabilitiesBr")[0].GetString());
        }

        [Theory]
        [InlineData("tooMany")]
        [InlineData("emptyItem")]
        [InlineData("tooLong")]
        public async Task Put_InvalidCapabilities_Returns400AndSavesNothing(string invalidCase)
        {
            using var factory = new ApiFactory();
            await SeedReactWithTwoProjects(factory);
            var client = factory.CreateSignedClient();
            string[] capabilities = invalidCase switch
            {
                "tooMany" => Enumerable.Range(1, 16).Select(i => $"Item {i}").ToArray(),
                "emptyItem" => new[] { "Valid", "" },
                _ => new[] { new string('a', 151) }
            };

            var response = await client.PutAsJsonAsync($"/skills/{ReactId}", SkillBody(capabilities, new[] { "Válido" }));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("message").GetString()));
            var stored = await factory.WithDbContext(context => context.Skills.AsNoTracking().SingleAsync(s => s.Id == ReactId));
            Assert.Equal(new[] { "Build UIs", "Write hooks", "Test components" }, stored.Capabilities);
            Assert.Null(stored.Description);
        }

        [Fact]
        public async Task Put_UnknownSkill_Returns404()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();

            var response = await client.PutAsJsonAsync("/skills/999", SkillBody());

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task PutUsage_ValidTexts_Returns200AndReadShowsUsage()
        {
            using var factory = new ApiFactory();
            await SeedReactWithTwoProjects(factory);
            var client = factory.CreateSignedClient();

            var response = await client.PutAsJsonAsync(
                $"/projects/{LegacyId}/skills/{ReactId}/usage", new { usage = "Rewrote the UI", usageBr = "Reescreveu a UI" });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("success").GetBoolean());
            var read = await client.GetFromJsonAsync<JsonElement>($"/skills/{ReactId}");
            var legacy = read.GetProperty("projects").EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == LegacyId);
            Assert.Equal("Rewrote the UI", legacy.GetProperty("usage").GetString());
            Assert.Equal("Reescreveu a UI", legacy.GetProperty("usageBr").GetString());
        }

        [Fact]
        public async Task PutUsage_501Characters_Returns400WithMessage()
        {
            using var factory = new ApiFactory();
            await SeedReactWithTwoProjects(factory);
            var client = factory.CreateSignedClient();

            var response = await client.PutAsJsonAsync(
                $"/projects/{PortfolioId}/skills/{ReactId}/usage", new { usage = new string('a', 501), usageBr = "Uso" });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("O campo usage deve ter no máximo 500 caracteres.", json.GetProperty("message").GetString());
        }

        [Theory]
        [InlineData(999, ReactId)]
        [InlineData(PortfolioId, 999)]
        [InlineData(LegacyId, NodeId)]
        public async Task PutUsage_MissingProjectSkillOrLink_Returns404(int projectId, int skillId)
        {
            using var factory = new ApiFactory();
            await SeedReactWithTwoProjects(factory);
            var client = factory.CreateSignedClient();

            var response = await client.PutAsJsonAsync(
                $"/projects/{projectId}/skills/{skillId}/usage", new { usage = "Usage", usageBr = "Uso" });

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Vínculo entre projeto e skill não encontrado", json.GetProperty("message").GetString());
        }

        [Fact]
        public async Task PutUsage_EmptyEnglishUsage_ClearsEnglishAndKeepsPortuguese()
        {
            using var factory = new ApiFactory();
            await SeedReactWithTwoProjects(factory);
            var client = factory.CreateSignedClient();

            var response = await client.PutAsJsonAsync(
                $"/projects/{PortfolioId}/skills/{ReactId}/usage", new { usage = "", usageBr = "Construiu a UI" });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var read = await client.GetFromJsonAsync<JsonElement>($"/skills/{ReactId}");
            var portfolio = read.GetProperty("projects").EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == PortfolioId);
            Assert.Equal(JsonValueKind.Null, portfolio.GetProperty("usage").ValueKind);
            Assert.Equal("Construiu a UI", portfolio.GetProperty("usageBr").GetString());
        }

        [Fact]
        public async Task PutProject_OnlyReactInSkillIds_KeepsReactUsageAndUnlinksNode()
        {
            using var factory = new ApiFactory();
            await SeedReactWithTwoProjects(factory);
            var client = factory.CreateSignedClient();

            var response = await client.PutAsJsonAsync($"/projects/{PortfolioId}", ProjectBody(ReactId));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var react = await client.GetFromJsonAsync<JsonElement>($"/skills/{ReactId}");
            var portfolio = react.GetProperty("projects").EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == PortfolioId);
            Assert.Equal("Built the UI", portfolio.GetProperty("usage").GetString());
            var node = await client.GetFromJsonAsync<JsonElement>($"/skills/{NodeId}");
            Assert.Empty(node.GetProperty("projects").EnumerateArray());
        }

        [Fact]
        public async Task GetProject_SkillsKeepPreviousShape()
        {
            using var factory = new ApiFactory();
            await SeedReactWithTwoProjects(factory);
            var client = factory.CreateSignedClient();

            var project = await client.GetFromJsonAsync<JsonElement>($"/projects/{PortfolioId}");

            var skill = project.GetProperty("skills").EnumerateArray().Single(s => s.GetProperty("id").GetInt32() == ReactId);
            Assert.Equal("React", skill.GetProperty("name").GetString());
            Assert.False(skill.TryGetProperty("capabilities", out _));
            Assert.False(skill.TryGetProperty("projects", out _));
        }

        [Fact]
        public async Task PutUsage_WithoutHmacHeaders_Returns401()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateClient();

            var response = await client.PutAsJsonAsync(
                $"/projects/{PortfolioId}/skills/{ReactId}/usage", new { usage = "Usage", usageBr = "Uso" });

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }
}
