using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ApiProjetos.Domains.Entities;
using ApiProjetos.Services.Auth;
using ApiProjetos.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ApiProjetos.Tests.Endpoints
{
    public class AuthEndpointsTests
    {
        private const string OtherOrigin = "198.51.100.20";

        private static Task<HttpResponseMessage> Login(
            HttpClient client, string? username, string? password, string? origin = null)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/auth/login")
            {
                Content = JsonContent.Create(new { username, password })
            };
            if (origin != null) request.Headers.Add("X-Forwarded-For", origin);
            return client.SendAsync(request);
        }

        private static Task<HttpResponseMessage> LoginAsOwner(HttpClient client, string? origin = null) =>
            Login(client, ApiFactory.AdminUsername, ApiFactory.AdminPassword, origin);

        private static async Task<string> BodyMessage(HttpResponseMessage response) =>
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString()!;

        private static HttpClient WithBearer(ApiFactory factory, string token)
        {
            var client = factory.CreateSignedClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        // ---- Login: sucesso e falha ----

        [Fact]
        public async Task Login_CorrectCredentials_ReturnsTokenAndValidity()
        {
            using var factory = new ApiFactory();

            var response = await LoginAsOwner(factory.CreateSignedClient());

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(string.IsNullOrEmpty(json.GetProperty("accessToken").GetString()));
            Assert.Equal("Bearer", json.GetProperty("tokenType").GetString());
            Assert.Equal(3600, json.GetProperty("expiresIn").GetInt32());
        }

        [Fact]
        public async Task Login_UnknownUserAndWrongPassword_ReturnSame401AndMessage()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();

            var unknownUser = await Login(client, "nobody", ApiFactory.AdminPassword);
            var wrongPassword = await Login(client, ApiFactory.AdminUsername, "wrong");

            Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
            Assert.Equal(await unknownUser.Content.ReadAsStringAsync(), await wrongPassword.Content.ReadAsStringAsync());
            Assert.Equal("Credenciais inválidas", await BodyMessage(wrongPassword));
        }

        [Fact]
        public async Task Login_EmptyBody_Returns401()
        {
            using var factory = new ApiFactory();

            var response = await factory.CreateSignedClient()
                .PostAsync("/auth/login", JsonContent.Create(new { }));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Login_WithoutHmacHeaders_StillGets401FromTheHmacMiddlewareAndRecordsNoAttempt()
        {
            using var factory = new ApiFactory();

            var response = await Login(factory.CreateClient(), ApiFactory.AdminUsername, ApiFactory.AdminPassword);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("Headers ausentes", await BodyMessage(response));
            Assert.Equal(0, await factory.WithDbContext(c => c.LoginAttempts.CountAsync()));
        }

        [Fact]
        public async Task Login_CredentialsNotConfigured_RefusesEvenWithAnyCredentials()
        {
            using var factory = new ApiFactory(configureAdmin: false);
            var client = factory.CreateSignedClient();

            Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, "admin", "admin")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, "", "")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, null, null)).StatusCode);
        }

        // ---- Login: limite de tentativas ----

        [Fact]
        public async Task Login_EleventhAttemptInWindowWithCorrectPassword_Returns429WithRetryAfter()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();
            for (var i = 0; i < 10; i++)
                Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, ApiFactory.AdminUsername, "wrong", "203.0.113.7")).StatusCode);

            var response = await LoginAsOwner(client, "203.0.113.7");

            Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
            Assert.True(response.Headers.RetryAfter?.Delta > TimeSpan.Zero);
            Assert.DoesNotContain("accessToken", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Login_AfterTheWindowPasses_WorksAgain()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();
            for (var i = 0; i < 10; i++) await Login(client, ApiFactory.AdminUsername, "wrong", "203.0.113.7");
            Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsOwner(client, "203.0.113.7")).StatusCode);

            factory.Time.Advance(TimeSpan.FromMinutes(15));

            Assert.Equal(HttpStatusCode.OK, (await LoginAsOwner(client, "203.0.113.7")).StatusCode);
        }

        [Fact]
        public async Task Login_AnotherOrigin_IsNotAffectedByTheBlock()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();
            for (var i = 0; i < 11; i++) await Login(client, ApiFactory.AdminUsername, "wrong", "203.0.113.7");

            Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsOwner(client, "203.0.113.7")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await LoginAsOwner(client, OtherOrigin)).StatusCode);
        }

        [Fact]
        public async Task Login_ForwardedForChain_UsesOnlyTheEntryAddedByTheNearestProxy()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateSignedClient();
            // O cliente tenta variar o primeiro valor; o proxy mais proximo sempre acrescenta 203.0.113.7.
            for (var i = 0; i < 10; i++)
                await Login(client, ApiFactory.AdminUsername, "wrong", $"10.0.0.{i}, 203.0.113.7");

            var response = await LoginAsOwner(client, "10.0.0.99, 203.0.113.7");

            Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        // ---- Escritas protegidas ----

        public static IEnumerable<object[]> WriteRoutes() => new[]
        {
            new object[] { "POST", "/skills" },
            new object[] { "PUT", "/skills/1" },
            new object[] { "DELETE", "/skills/1" },
            new object[] { "POST", "/projects" },
            new object[] { "PUT", "/projects/1" },
            new object[] { "DELETE", "/projects/1" },
            new object[] { "PUT", "/projects/1/skills/1/usage" },
            new object[] { "POST", "/experiences" },
            new object[] { "PUT", "/experiences/1" },
            new object[] { "DELETE", "/experiences/1" }
        };

        private static async Task SeedOneOfEach(ApiFactory factory)
        {
            await factory.WithDbContext(async context =>
            {
                var skill = new Skill { Id = 1, Name = "Original skill" };
                var project = new Project { Id = 1, Name = "Original project", StartDate = new DateOnly(2024, 1, 1), AiUsage = "none" };
                context.AddRange(
                    skill,
                    project,
                    new Experience { Id = 1, Company = "Original company", Role = "Dev", RoleBr = "Dev", StartDate = new DateOnly(2024, 1, 1) });
                context.ProjectSkills.Add(new ProjectSkill { Project = project, Skill = skill, Usage = "Original usage" });
                return await context.SaveChangesAsync();
            });
        }

        private static HttpRequestMessage ValidWrite(string method, string url)
        {
            object body = url switch
            {
                var u when u.EndsWith("/usage") => new { usage = "Changed", usageBr = "Alterado" },
                var u when u.StartsWith("/skills") => new { name = "Changed skill", description = "d", descriptionBr = "d", stars = 1, yearsExperience = 1, urlImg = "x" },
                var u when u.StartsWith("/projects") => new { name = "Changed project", startDate = "2024-03-01", aiUsage = "none" },
                _ => new { company = "Changed company", role = "Dev", roleBr = "Dev", startDate = "2024-03-01" }
            };
            var request = new HttpRequestMessage(new HttpMethod(method), url);
            if (method != "DELETE") request.Content = JsonContent.Create(body);
            return request;
        }

        private static async Task AssertNothingChanged(ApiFactory factory)
        {
            await factory.WithDbContext(async context =>
            {
                Assert.Equal(new[] { "Original skill" }, await context.Skills.Select(s => s.Name).ToArrayAsync());
                Assert.Equal(new[] { "Original project" }, await context.Projects.Select(p => p.Name).ToArrayAsync());
                Assert.Equal(new[] { "Original company" }, await context.Experiences.Select(e => e.Company).ToArrayAsync());
                Assert.Equal(new[] { "Original usage" }, await context.ProjectSkills.Select(ps => ps.Usage!).ToArrayAsync());
                return 0;
            });
        }

        [Theory]
        [MemberData(nameof(WriteRoutes))]
        public async Task Write_WithoutToken_Returns401AndChangesNothing(string method, string url)
        {
            using var factory = new ApiFactory();
            await SeedOneOfEach(factory);

            var response = await factory.CreateSignedClient().SendAsync(ValidWrite(method, url));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
            await AssertNothingChanged(factory);
        }

        [Theory]
        [MemberData(nameof(WriteRoutes))]
        public async Task Write_WithInvalidToken_Returns401AndChangesNothing(string method, string url)
        {
            using var factory = new ApiFactory();
            await SeedOneOfEach(factory);

            var response = await WithBearer(factory, "not-a-real-token").SendAsync(ValidWrite(method, url));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            await AssertNothingChanged(factory);
        }

        [Theory]
        [MemberData(nameof(WriteRoutes))]
        public async Task Write_WithTamperedToken_Returns401AndChangesNothing(string method, string url)
        {
            using var factory = new ApiFactory();
            await SeedOneOfEach(factory);
            var token = factory.Services.GetRequiredService<AdminTokenService>().Issue("admin").AccessToken;
            var tampered = token[..^1] + (token[^1] == 'A' ? 'B' : 'A');

            var response = await WithBearer(factory, tampered).SendAsync(ValidWrite(method, url));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            await AssertNothingChanged(factory);
        }

        [Theory]
        [MemberData(nameof(WriteRoutes))]
        public async Task Write_WithTokenIssuedMoreThanOneHourAgo_Returns401AndChangesNothing(string method, string url)
        {
            using var factory = new ApiFactory();
            await SeedOneOfEach(factory);
            var token = (await (await LoginAsOwner(factory.CreateSignedClient())).Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("accessToken").GetString()!;
            factory.Time.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));

            var response = await WithBearer(factory, token).SendAsync(ValidWrite(method, url));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            await AssertNothingChanged(factory);
        }

        [Theory]
        [MemberData(nameof(WriteRoutes))]
        public async Task Write_ExpiredAndTamperedTokens_GetTheSameResponse(string method, string url)
        {
            using var factory = new ApiFactory();
            await SeedOneOfEach(factory);
            var token = (await (await LoginAsOwner(factory.CreateSignedClient())).Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("accessToken").GetString()!;
            var tampered = await WithBearer(factory, token + "x").SendAsync(ValidWrite(method, url));
            factory.Time.Advance(TimeSpan.FromHours(2));
            var expired = await WithBearer(factory, token).SendAsync(ValidWrite(method, url));

            Assert.Equal(tampered.StatusCode, expired.StatusCode);
            Assert.Equal(await tampered.Content.ReadAsStringAsync(), await expired.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Write_WithWrongAuthorizationScheme_Returns401()
        {
            using var factory = new ApiFactory();
            var token = (await (await LoginAsOwner(factory.CreateSignedClient())).Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("accessToken").GetString()!;
            var client = factory.CreateSignedClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", token);

            var response = await client.SendAsync(ValidWrite("POST", "/skills"));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Write_TokenSignedWithAnotherKey_Returns401()
        {
            using var factory = new ApiFactory();
            var foreignConfig = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["AdminAuth:TokenSigningKey"] = "another-signing-key-with-32-chars-min!" }).Build();
            var foreignToken = new AdminTokenService(foreignConfig, factory.Time).Issue("admin").AccessToken;

            var response = await WithBearer(factory, foreignToken).SendAsync(ValidWrite("POST", "/skills"));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Write_SigningKeyNotConfigured_Returns401EvenWithAnyToken()
        {
            using var factory = new ApiFactory(configureAdmin: false);
            var token = new AdminTokenService(
                new ConfigurationBuilder().AddInMemoryCollection(
                    new Dictionary<string, string?> { ["AdminAuth:TokenSigningKey"] = ApiFactory.TokenSigningKey }).Build(),
                factory.Time).Issue("admin").AccessToken;

            var response = await WithBearer(factory, token).SendAsync(ValidWrite("POST", "/skills"));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Write_WithValidTokenFromLoginAndHmac_Works()
        {
            using var factory = new ApiFactory();
            await SeedOneOfEach(factory);
            var token = (await (await LoginAsOwner(factory.CreateSignedClient())).Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("accessToken").GetString()!;
            var client = WithBearer(factory, token);

            var created = await client.SendAsync(ValidWrite("POST", "/skills"));
            var updated = await client.SendAsync(ValidWrite("PUT", "/projects/1"));
            var usage = await client.SendAsync(ValidWrite("PUT", "/projects/1/skills/1/usage"));
            var deleted = await client.SendAsync(ValidWrite("DELETE", "/experiences/1"));

            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
            Assert.Equal(HttpStatusCode.OK, usage.StatusCode);
            Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        }

        [Fact]
        public async Task Write_TokenStillValidJustBeforeOneHour()
        {
            using var factory = new ApiFactory();
            var token = (await (await LoginAsOwner(factory.CreateSignedClient())).Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("accessToken").GetString()!;
            factory.Time.Advance(TimeSpan.FromSeconds(3599));

            var response = await WithBearer(factory, token).SendAsync(ValidWrite("POST", "/skills"));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task Write_ValidTokenWithoutHmacHeaders_StillRejectedByHmacMiddleware()
        {
            using var factory = new ApiFactory();
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", factory.Services.GetRequiredService<AdminTokenService>().Issue("admin").AccessToken);

            var response = await client.SendAsync(ValidWrite("POST", "/skills"));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("Headers ausentes", await BodyMessage(response));
        }

        [Fact]
        public async Task Write_OnUnknownRouteWithoutToken_IsAlsoDenied()
        {
            using var factory = new ApiFactory();

            var response = await factory.CreateSignedClient().PostAsync("/new-resource", JsonContent.Create(new { }));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        // ---- Leituras seguem abertas ----

        [Theory]
        [InlineData("/skills")]
        [InlineData("/skills/1")]
        [InlineData("/projects")]
        [InlineData("/projects/1")]
        [InlineData("/experiences")]
        [InlineData("/experiences/1")]
        public async Task Get_WithHmacAndWithoutToken_Returns200(string url)
        {
            using var factory = new ApiFactory();
            await SeedOneOfEach(factory);

            var response = await factory.CreateSignedClient().GetAsync(url);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Get_WithInvalidToken_IsIgnored()
        {
            using var factory = new ApiFactory();

            var response = await WithBearer(factory, "garbage").GetAsync("/skills");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Get_WhenAdminIsNotConfigured_StillWorks()
        {
            using var factory = new ApiFactory(configureAdmin: false);

            var response = await factory.CreateSignedClient().GetAsync("/projects");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}
