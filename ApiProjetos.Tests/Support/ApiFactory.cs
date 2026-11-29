using System.Security.Cryptography;
using System.Text;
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

        private readonly string _databaseName = $"api-tests-{Guid.NewGuid()}";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");

            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [$"ApiProjects:{ApiKey}"] = ApiSecret
                });
            });

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<PostgreDBSettings>>();
                services.RemoveAll<IDbContextOptionsConfiguration<PostgreDBSettings>>();
                services.AddDbContext<PostgreDBSettings>(options => options.UseInMemoryDatabase(_databaseName));

                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new FixedTimeProvider());
            });
        }

        public HttpClient CreateSignedClient()
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", ApiKey);
            client.DefaultRequestHeaders.Add("X-Api-Signature", Sign(ApiKey, ApiSecret));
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
