using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApiProjetos.Domains.Entities;
using ApiProjetos.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Tests.Endpoints
{
    public class ProjectEndpointsTests
    {
        private static object ProjectBody(
            string? startDate = "2024-03-15",
            string? endDate = null,
            string? aiUsage = "assisted") => new
            {
                name = "Portfolio",
                description = "Personal website",
                descriptionBr = "Site pessoal",
                shortDescription = "Website",
                shortDescriptionBr = "Site",
                startDate,
                endDate,
                aiUsage,
                skillIds = Array.Empty<int>()
            };

        [Fact]
        public async Task GetById_ProjectWithDatesAndAiUsage_ReturnsFieldsInContractFormat()
        {
            using var factory = new ApiFactory();
            var id = await factory.WithDbContext(async context =>
            {
                var project = new Project
                {
                    Name = "Portfolio",
                    StartDate = new DateOnly(2024, 3, 1),
                    EndDate = new DateOnly(2024, 6, 1),
                    AiUsage = "assisted"
                };
                context.Projects.Add(project);
                await context.SaveChangesAsync();
                return project.Id;
            });
            var client = factory.CreateSignedClient();

            var response = await client.GetAsync($"/projects/{id}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("2024-03-01", json.GetProperty("startDate").GetString());
            Assert.Equal("2024-06-01", json.GetProperty("endDate").GetString());
            Assert.Equal("assisted", json.GetProperty("aiUsage").GetString());
            Assert.Equal("Portfolio", json.GetProperty("name").GetString());
        }

        [Fact]
        public async Task GetAll_LegacyProjectWithoutDates_ReturnsNullDatesAndNone()
        {
            using var factory = new ApiFactory();
            await factory.WithDbContext(async context =>
            {
                context.Projects.Add(new Project { Name = "Legacy" });
                return await context.SaveChangesAsync();
            });
            var client = factory.CreateSignedClient();

            var response = await client.GetAsync("/projects");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            var project = Assert.Single(json.EnumerateArray());
            Assert.Equal(JsonValueKind.Null, project.GetProperty("startDate").ValueKind);
            Assert.Equal(JsonValueKind.Null, project.GetProperty("endDate").ValueKind);
            Assert.Equal("none", project.GetProperty("aiUsage").GetString());
            Assert.True(project.TryGetProperty("skills", out _));
        }

        [Fact]
        public async Task Post_ValidProject_Returns201AndStoresNormalizedFields()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();

            var response = await client.PostAsJsonAsync("/projects", ProjectBody(aiUsage: "Generated"));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var created = await response.Content.ReadFromJsonAsync<JsonElement>();
            var id = created.GetProperty("id").GetInt32();
            Assert.NotNull(response.Headers.Location);

            var read = await client.GetFromJsonAsync<JsonElement>($"/projects/{id}");
            Assert.Equal("2024-03-01", read.GetProperty("startDate").GetString());
            Assert.Equal(JsonValueKind.Null, read.GetProperty("endDate").ValueKind);
            Assert.Equal("generated", read.GetProperty("aiUsage").GetString());
        }

        [Theory]
        [InlineData(null, null, "assisted")]
        [InlineData("2024-03-15", "2024-02-01", "assisted")]
        [InlineData("2026-12-01", null, "assisted")]
        [InlineData("2024-03-15", null, "partial")]
        public async Task Post_InvalidProject_Returns400WithPortugueseMessageAndSavesNothing(
            string? startDate, string? endDate, string? aiUsage)
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();

            var response = await client.PostAsJsonAsync("/projects", ProjectBody(startDate, endDate, aiUsage));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.StartsWith("O campo ", json.GetProperty("message").GetString());
            var count = await factory.WithDbContext(context => context.Projects.CountAsync());
            Assert.Equal(0, count);
        }

        [Fact]
        public async Task Put_InvalidProject_Returns400AndKeepsStoredValues()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();
            var created = await client.PostAsJsonAsync("/projects", ProjectBody());
            var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

            var response = await client.PutAsJsonAsync($"/projects/{id}", ProjectBody(aiUsage: "invalid"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("O campo aiUsage deve ser none, assisted ou generated.", json.GetProperty("message").GetString());
            var read = await client.GetFromJsonAsync<JsonElement>($"/projects/{id}");
            Assert.Equal("assisted", read.GetProperty("aiUsage").GetString());
        }

        [Fact]
        public async Task Put_ValidProject_Returns200AndStoresNormalizedFields()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();
            var created = await client.PostAsJsonAsync("/projects", ProjectBody());
            var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

            var response = await client.PutAsJsonAsync($"/projects/{id}", ProjectBody("2024-03-15", "2024-06-30", "NONE"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var read = await client.GetFromJsonAsync<JsonElement>($"/projects/{id}");
            Assert.Equal("2024-06-01", read.GetProperty("endDate").GetString());
            Assert.Equal("none", read.GetProperty("aiUsage").GetString());
        }

        [Fact]
        public async Task Put_UnknownProject_Returns404()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();

            var response = await client.PutAsJsonAsync("/projects/999", ProjectBody());

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task GetAll_WithoutHmacHeaders_Returns401()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateClient();

            var response = await client.GetAsync("/projects");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task GetAll_WithInvalidSignature_Returns401()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", ApiFactory.ApiKey);
            client.DefaultRequestHeaders.Add("X-Api-Signature", ApiFactory.Sign(ApiFactory.ApiKey, "wrong-secret"));

            var response = await client.GetAsync("/projects");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task GetAll_WithUnknownApiKey_Returns403()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", "unknown-client");
            client.DefaultRequestHeaders.Add("X-Api-Signature", ApiFactory.Sign("unknown-client", ApiFactory.ApiSecret));

            var response = await client.GetAsync("/projects");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }
}
