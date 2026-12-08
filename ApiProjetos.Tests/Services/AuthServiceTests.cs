using ApiProjetos.Services.Auth;
using ApiProjetos.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ApiProjetos.Tests.Services
{
    public class AuthServiceTests
    {
        private const string Username = "owner";
        private const string Password = "s3cret-Pass-Value";
        private const string Key = "unit-test-signing-key-with-32-chars-min";
        private const string Origin = "203.0.113.7";

        private sealed class CapturingLogger : ILogger<AuthService>
        {
            public List<string> Messages { get; } = new();

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
        }

        private static AuthService Create(
            PostgreDBSettings context,
            ManualTimeProvider time,
            bool configured = true,
            ILogger<AuthService>? logger = null)
        {
            var settings = new Dictionary<string, string?>();
            if (configured)
            {
                settings["AdminAuth:Username"] = Username;
                settings["AdminAuth:Password"] = Password;
                settings["AdminAuth:TokenSigningKey"] = Key;
            }
            var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
            return new AuthService(context, config, new AdminTokenService(config, time), time,
                logger ?? new CapturingLogger());
        }

        private static LoginInputDto Wrong() => new() { Username = Username, Password = "wrong" };
        private static LoginInputDto Right() => new() { Username = Username, Password = Password };

        [Fact]
        public async Task Login_CorrectCredentials_ReturnsTokenAndValidity()
        {
            var service = Create(TestDbContextFactory.CreateInMemory(), new ManualTimeProvider());

            var result = await service.Login(Right(), Origin);

            Assert.Equal(LoginStatus.Success, result.Status);
            Assert.False(string.IsNullOrEmpty(result.Token!.AccessToken));
            Assert.Equal(3600, result.Token.ExpiresIn);
        }

        [Theory]
        [InlineData("someone-else", Password)]
        [InlineData(Username, "wrong")]
        [InlineData("", "")]
        [InlineData(null, null)]
        public async Task Login_WrongOrMissingCredentials_ReturnsTheSameInvalidResult(string? user, string? password)
        {
            var service = Create(TestDbContextFactory.CreateInMemory(), new ManualTimeProvider());

            var result = await service.Login(new LoginInputDto { Username = user, Password = password }, Origin);

            Assert.Equal(LoginStatus.InvalidCredentials, result.Status);
            Assert.Null(result.Token);
        }

        [Fact]
        public async Task Login_NullBody_IsInvalidCredentials()
        {
            var service = Create(TestDbContextFactory.CreateInMemory(), new ManualTimeProvider());

            var result = await service.Login(null, Origin);

            Assert.Equal(LoginStatus.InvalidCredentials, result.Status);
        }

        [Fact]
        public async Task Login_CredentialsNotConfigured_AlwaysRefuses()
        {
            var service = Create(TestDbContextFactory.CreateInMemory(), new ManualTimeProvider(), configured: false);

            Assert.Equal(LoginStatus.InvalidCredentials, (await service.Login(Right(), Origin)).Status);
            Assert.Equal(LoginStatus.InvalidCredentials, (await service.Login(new LoginInputDto(), Origin)).Status);
        }

        [Fact]
        public async Task Login_TenAttemptsThenEleventhWithCorrectPassword_IsTooManyAttempts()
        {
            var service = Create(TestDbContextFactory.CreateInMemory(), new ManualTimeProvider());
            for (var i = 0; i < 10; i++)
                Assert.Equal(LoginStatus.InvalidCredentials, (await service.Login(Wrong(), Origin)).Status);

            var result = await service.Login(Right(), Origin);

            Assert.Equal(LoginStatus.TooManyAttempts, result.Status);
            Assert.Null(result.Token);
            Assert.True(result.RetryAfterSeconds is > 0 and <= 900);
        }

        [Fact]
        public async Task Login_TenthAttemptWithCorrectPassword_StillSucceeds()
        {
            var service = Create(TestDbContextFactory.CreateInMemory(), new ManualTimeProvider());
            for (var i = 0; i < 9; i++) await service.Login(Wrong(), Origin);

            Assert.Equal(LoginStatus.Success, (await service.Login(Right(), Origin)).Status);
        }

        [Fact]
        public async Task Login_AfterTheWindowPasses_AllowsAgain()
        {
            var time = new ManualTimeProvider();
            var service = Create(TestDbContextFactory.CreateInMemory(), time);
            for (var i = 0; i < 10; i++) await service.Login(Wrong(), Origin);
            Assert.Equal(LoginStatus.TooManyAttempts, (await service.Login(Right(), Origin)).Status);

            time.Advance(TimeSpan.FromMinutes(15));

            Assert.Equal(LoginStatus.Success, (await service.Login(Right(), Origin)).Status);
        }

        [Fact]
        public async Task Login_BlockedAttempts_DoNotExtendTheWindow()
        {
            var time = new ManualTimeProvider();
            var service = Create(TestDbContextFactory.CreateInMemory(), time);
            for (var i = 0; i < 10; i++) await service.Login(Wrong(), Origin);
            time.Advance(TimeSpan.FromMinutes(10));
            Assert.Equal(LoginStatus.TooManyAttempts, (await service.Login(Right(), Origin)).Status);

            time.Advance(TimeSpan.FromMinutes(5));

            Assert.Equal(LoginStatus.Success, (await service.Login(Right(), Origin)).Status);
        }

        [Fact]
        public async Task Login_AnotherOrigin_HasItsOwnLimit()
        {
            var service = Create(TestDbContextFactory.CreateInMemory(), new ManualTimeProvider());
            for (var i = 0; i < 11; i++) await service.Login(Wrong(), Origin);

            Assert.Equal(LoginStatus.Success, (await service.Login(Right(), "198.51.100.20")).Status);
        }

        [Fact]
        public async Task Login_LimitIsSharedAcrossInstancesThatUseTheSameDatabase()
        {
            var database = $"shared-{Guid.NewGuid()}";
            var time = new ManualTimeProvider();
            for (var i = 0; i < 10; i++)
            {
                // Cada tentativa chega a uma instancia nova (contexto e servico novos).
                var instance = Create(TestDbContextFactory.CreateInMemory(database), time);
                await instance.Login(Wrong(), Origin);
            }

            var eleventh = Create(TestDbContextFactory.CreateInMemory(database), time);

            Assert.Equal(LoginStatus.TooManyAttempts, (await eleventh.Login(Right(), Origin)).Status);
        }

        [Fact]
        public async Task Login_PrunesExpiredAttemptsAndStoresOnlyAHashOfTheOrigin()
        {
            var database = $"prune-{Guid.NewGuid()}";
            var time = new ManualTimeProvider();
            var service = Create(TestDbContextFactory.CreateInMemory(database), time);
            await service.Login(Wrong(), Origin);
            time.Advance(TimeSpan.FromMinutes(16));

            await service.Login(Wrong(), Origin);

            using var context = TestDbContextFactory.CreateInMemory(database);
            var rows = await context.LoginAttempts.ToListAsync();
            Assert.Single(rows);
            Assert.DoesNotContain(Origin, rows[0].OriginHash);
        }

        [Fact]
        public async Task Login_Logs_NeverContainPasswordsOrTokens()
        {
            var logger = new CapturingLogger();
            var service = Create(TestDbContextFactory.CreateInMemory(), new ManualTimeProvider(), logger: logger);

            var ok = await service.Login(Right(), Origin);
            await service.Login(new LoginInputDto { Username = "mistyped-user", Password = "typed-wrong-password" }, Origin);

            Assert.NotEmpty(logger.Messages);
            var all = string.Join('\n', logger.Messages);
            Assert.DoesNotContain(Password, all);
            Assert.DoesNotContain("typed-wrong-password", all);
            Assert.DoesNotContain("mistyped-user", all);
            Assert.DoesNotContain(ok.Token!.AccessToken, all);
            Assert.DoesNotContain(Origin, all);
        }
    }
}
