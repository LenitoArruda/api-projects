using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApiProjetos.Domains.Entities;
using ApiProjetos.Tests.Support;
using Microsoft.AspNetCore.Hosting;

namespace ApiProjetos.Tests.Endpoints
{
    public class ExperienceEndpointsTests
    {
        private const int ReactId = 10;
        private const int NodeId = 11;

        private static async Task SeedSkills(ApiFactory factory)
        {
            await factory.WithDbContext(async context =>
            {
                context.Skills.AddRange(
                    new Skill
                    {
                        Id = ReactId,
                        Name = "React",
                        Capabilities = new List<string> { "Build UIs" },
                        CapabilitiesBr = new List<string> { "Construir UIs" }
                    },
                    new Skill { Id = NodeId, Name = "Node.js" });
                return await context.SaveChangesAsync();
            });
        }

        private static object Body(
            string? startDate = "2023-06-15",
            string? endDate = "2024-01-20",
            object[]? activities = null,
            int[]? skillIds = null,
            string? role = "Software Engineer") => new
            {
                company = "Acme",
                companyBr = (string?)null,
                role,
                roleBr = "Engenheiro de Software",
                startDate,
                endDate,
                activities = activities ?? new object[]
                {
                    new { description = "Activity A", descriptionBr = "Atividade A" },
                    new { description = "Activity B", descriptionBr = "Atividade B" }
                },
                skillIds = skillIds ?? new[] { ReactId, NodeId, 999 }
            };

        private static async Task<int> PostValid(HttpClient client, object? body = null)
        {
            var response = await client.PostAsJsonAsync("/experiences", body ?? Body());
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        }

        [Fact]
        public async Task Post_ValidBody_Returns201WithIdAndLocation_AndGetReadsNormalizedData()
        {
            using var factory = new ApiFactory();
            await SeedSkills(factory);
            var client = factory.CreateSignedClient();

            var response = await client.PostAsJsonAsync("/experiences", Body());

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
            Assert.EndsWith($"/experiences/{id}", response.Headers.Location!.ToString());

            var json = await (await client.GetAsync($"/experiences/{id}")).Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(id, json.GetProperty("id").GetInt32());
            Assert.Equal("Acme", json.GetProperty("company").GetString());
            Assert.Equal(JsonValueKind.Null, json.GetProperty("companyBr").ValueKind);
            Assert.Equal("Software Engineer", json.GetProperty("role").GetString());
            Assert.Equal("Engenheiro de Software", json.GetProperty("roleBr").GetString());
            Assert.Equal(JsonValueKind.Null, json.GetProperty("location").ValueKind);
            Assert.Equal("2023-06-01", json.GetProperty("startDate").GetString());
            Assert.Equal("2024-01-01", json.GetProperty("endDate").GetString());

            var activities = json.GetProperty("activities").EnumerateArray().ToList();
            Assert.Equal(new[] { "Activity A", "Activity B" }, activities.Select(a => a.GetProperty("description").GetString()));
            Assert.Equal(new[] { "Atividade A", "Atividade B" }, activities.Select(a => a.GetProperty("descriptionBr").GetString()));

            var skills = json.GetProperty("skills").EnumerateArray().ToList();
            Assert.Equal(new[] { "React", "Node.js" }, skills.Select(s => s.GetProperty("name").GetString()));
            Assert.All(skills, s =>
            {
                Assert.False(s.TryGetProperty("capabilities", out _));
                Assert.False(s.TryGetProperty("capabilitiesBr", out _));
                Assert.False(s.TryGetProperty("projects", out _));
            });
        }

        [Fact]
        public async Task GetById_CurrentJob_ReturnsNullEndDate()
        {
            using var factory = new ApiFactory();
            await SeedSkills(factory);
            var client = factory.CreateSignedClient();
            var id = await PostValid(client, Body(startDate: "2023-08-01", endDate: null));

            var json = await (await client.GetAsync($"/experiences/{id}")).Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(JsonValueKind.Null, json.GetProperty("endDate").ValueKind);
        }

        [Fact]
        public async Task GetAll_WithoutExperiences_Returns200WithEmptyList()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();

            var response = await client.GetAsync("/experiences");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(JsonValueKind.Array, json.ValueKind);
            Assert.Empty(json.EnumerateArray());
        }

        [Fact]
        public async Task GetAll_SeveralExperiences_ReturnsAllByIdWithActivitiesAndSkills()
        {
            using var factory = new ApiFactory();
            await SeedSkills(factory);
            var client = factory.CreateSignedClient();
            var first = await PostValid(client);
            var second = await PostValid(client, Body(startDate: "2021-01-01"));

            var json = await (await client.GetAsync("/experiences")).Content.ReadFromJsonAsync<JsonElement>();

            var items = json.EnumerateArray().ToList();
            Assert.Equal(new[] { first, second }, items.Select(i => i.GetProperty("id").GetInt32()));
            Assert.All(items, i => Assert.Equal(2, i.GetProperty("activities").GetArrayLength()));
            Assert.All(items, i => Assert.Equal(2, i.GetProperty("skills").GetArrayLength()));
        }

        [Fact]
        public async Task Post_InvalidBody_Returns400WithMessageAndStoresNothing()
        {
            using var factory = new ApiFactory();
            await SeedSkills(factory);
            var client = factory.CreateSignedClient();

            var response = await client.PostAsJsonAsync("/experiences", Body(startDate: "2030-01-01"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("message").GetString()));
            var all = await (await client.GetAsync("/experiences")).Content.ReadFromJsonAsync<JsonElement>();
            Assert.Empty(all.EnumerateArray());
        }

        [Fact]
        public async Task Post_MissingRole_Returns400()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();

            var response = await client.PostAsJsonAsync("/experiences", Body(role: null));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Put_ReplacesActivitiesAndSkills_AndKeepsThemWhenOmitted()
        {
            using var factory = new ApiFactory();
            await SeedSkills(factory);
            var client = factory.CreateSignedClient();
            var id = await PostValid(client);

            var replace = await client.PutAsJsonAsync($"/experiences/{id}", Body(
                activities: new object[] { new { description = "Activity C", descriptionBr = "Atividade C" } },
                skillIds: new[] { NodeId, ReactId }));
            Assert.Equal(HttpStatusCode.OK, replace.StatusCode);
            Assert.True((await replace.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("success").GetBoolean());

            var afterReplace = await (await client.GetAsync($"/experiences/{id}")).Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(
                new[] { "Activity C" },
                afterReplace.GetProperty("activities").EnumerateArray().Select(a => a.GetProperty("description").GetString()));
            Assert.Equal(
                new[] { "Node.js", "React" },
                afterReplace.GetProperty("skills").EnumerateArray().Select(s => s.GetProperty("name").GetString()));

            var omitted = await client.PutAsJsonAsync($"/experiences/{id}", new
            {
                company = "Acme Updated",
                role = "Engineer",
                roleBr = "Engenheiro",
                startDate = "2023-06-01"
            });
            Assert.Equal(HttpStatusCode.OK, omitted.StatusCode);
            var afterOmitted = await (await client.GetAsync($"/experiences/{id}")).Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Acme Updated", afterOmitted.GetProperty("company").GetString());
            Assert.Equal(1, afterOmitted.GetProperty("activities").GetArrayLength());
            Assert.Equal(2, afterOmitted.GetProperty("skills").GetArrayLength());

            var cleared = await client.PutAsJsonAsync($"/experiences/{id}", Body(activities: Array.Empty<object>(), skillIds: Array.Empty<int>()));
            Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
            var afterCleared = await (await client.GetAsync($"/experiences/{id}")).Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(0, afterCleared.GetProperty("activities").GetArrayLength());
            Assert.Equal(0, afterCleared.GetProperty("skills").GetArrayLength());
        }

        [Fact]
        public async Task Put_InvalidBody_Returns400()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();

            var response = await client.PutAsJsonAsync("/experiences/1", Body(startDate: null));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task UnknownId_ReturnsNotFoundForGetPutAndDelete_AndCreatesNothing()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();

            var get = await client.GetAsync("/experiences/42");
            var put = await client.PutAsJsonAsync("/experiences/42", Body());
            var delete = await client.DeleteAsync("/experiences/42");

            Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
            Assert.False(string.IsNullOrWhiteSpace((await get.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString()));
            var all = await (await client.GetAsync("/experiences")).Content.ReadFromJsonAsync<JsonElement>();
            Assert.Empty(all.EnumerateArray());
        }

        [Fact]
        public async Task Delete_ExistingExperience_Returns200AndKeepsSkills()
        {
            using var factory = new ApiFactory();
            await SeedSkills(factory);
            var client = factory.CreateSignedClient();
            var id = await PostValid(client);

            var response = await client.DeleteAsync($"/experiences/{id}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/experiences/{id}")).StatusCode);
            var skills = await (await client.GetAsync("/skills")).Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(2, skills.GetArrayLength());
        }

        [Fact]
        public async Task ExistingRoutes_AreUnchangedByExperiences()
        {
            using var factory = new ApiFactory();
            await SeedSkills(factory);
            var client = factory.CreateSignedClient();
            await PostValid(client);

            var skill = (await (await client.GetAsync($"/skills/{ReactId}")).Content.ReadFromJsonAsync<JsonElement>());
            var skillProperties = skill.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            Assert.Equal(
                new[] { "capabilities", "capabilitiesBr", "description", "descriptionBr", "id", "name", "projects", "stars", "urlImg", "yearsExperience" },
                skillProperties);

            var projects = await (await client.GetAsync("/projects")).Content.ReadFromJsonAsync<JsonElement>();
            Assert.Empty(projects.EnumerateArray());
        }

        [Fact]
        public async Task Swagger_DescribesExperienceRoutesAndModels()
        {
            using var factory = new ApiFactory().WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", ApiFactory.ApiKey);
            client.DefaultRequestHeaders.Add("X-Api-Signature", ApiFactory.Sign(ApiFactory.ApiKey, ApiFactory.ApiSecret));

            var response = await client.GetAsync("/swagger/v1/swagger.json");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var document = await response.Content.ReadFromJsonAsync<JsonElement>();
            var paths = document.GetProperty("paths");
            Assert.True(paths.TryGetProperty("/experiences", out var collection));
            Assert.True(collection.TryGetProperty("get", out _));
            Assert.True(collection.TryGetProperty("post", out _));
            Assert.True(paths.TryGetProperty("/experiences/{id}", out var item));
            Assert.True(item.TryGetProperty("get", out _));
            Assert.True(item.TryGetProperty("put", out _));
            Assert.True(item.TryGetProperty("delete", out _));

            var schemas = document.GetProperty("components").GetProperty("schemas");
            Assert.True(schemas.TryGetProperty("ExperienceInputDto", out var input));
            Assert.True(input.GetProperty("properties").TryGetProperty("skillIds", out _));
            Assert.True(schemas.TryGetProperty("ExperienceOutputDto", out var output));
            Assert.True(output.GetProperty("properties").TryGetProperty("activities", out _));
        }

        [Theory]
        [InlineData("GET", "/experiences")]
        [InlineData("GET", "/experiences/1")]
        [InlineData("POST", "/experiences")]
        [InlineData("PUT", "/experiences/1")]
        [InlineData("DELETE", "/experiences/1")]
        public async Task Routes_WithoutHmacHeaders_Return401(string method, string url)
        {
            using var factory = new ApiFactory();
            var client = factory.CreateClient();

            var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Routes_WithUnknownApiKey_Return403()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", "unknown-client");
            client.DefaultRequestHeaders.Add("X-Api-Signature", ApiFactory.Sign("unknown-client", ApiFactory.ApiSecret));

            var response = await client.GetAsync("/experiences");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }
}
