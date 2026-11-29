using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Tests.Support
{
    public static class TestDbContextFactory
    {
        public static PostgreDBSettings CreateInMemory(string? databaseName = null)
        {
            var options = new DbContextOptionsBuilder<PostgreDBSettings>()
                .UseInMemoryDatabase(databaseName ?? $"service-tests-{Guid.NewGuid()}")
                .Options;

            return new PostgreDBSettings(options);
        }
    }
}
