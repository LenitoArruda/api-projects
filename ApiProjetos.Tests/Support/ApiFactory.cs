using System.Security.Cryptography;
using System.Text;
using ApiProjetos.Services.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ApiProjetos.Tests.Support
{
    public class ApiFactory : WebApplicationFactory<Program>
    {
        public const string ApiKey = "test-client";
        public const string ApiSecret = "test-secret";
        public const string AdminUsername = "admin-test";
        public const string AdminPassword = "admin-test-password";
        public const string TokenSigningKey = "test-signing-key-with-at-least-32-chars!";

        private readonly string _databaseName = $"api-tests-{Guid.NewGuid()}";
        private readonly bool _configureAdmin;

        public ApiFactory() : this(true) { }

        public ApiFactory(bool configureAdmin)
        {
            _configureAdmin = configureAdmin;
        }

        public ManualTimeProvider Time { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");

            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                var settings = new Dictionary<string, string?>
                {
                    [$"ApiProjects:{ApiKey}"] = ApiSecret
                };
                if (_configureAdmin)
                {
                    settings["AdminAuth:Username"] = AdminUsername;
                    settings["AdminAuth:Password"] = AdminPassword;
                    settings["AdminAuth:TokenSigningKey"] = TokenSigningKey;
                }
                configuration.AddInMemoryCollection(settings);
            });

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<PostgreDBSettings>>();
                services.RemoveAll<IDbContextOptionsConfiguration<PostgreDBSettings>>();
                services.AddDbContext<PostgreDBSettings>(options => options.UseInMemoryDatabase(_databaseName));

                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(Time);
            });
        }

        public HttpClient CreateSignedClient()
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", ApiKey);
            client.DefaultRequestHeaders.Add("X-Api-Signature", Sign(ApiKey, ApiSecret));
            return client;
        }

        public HttpClient CreateAdminClient()
        {
            var client = CreateSignedClient();
            var token = Services.GetRequiredService<AdminTokenService>().Issue("admin").AccessToken;
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        public async Task<T> WithDbContext<T>(Func<PostgreDBSettings, Task<T>> action)
        {
            using var scope = Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<PostgreDBSettings>();
            return await action(context);
        }

        public static string Sign(string apiKey, string secret)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(apiKey)));
        }
    }
}
