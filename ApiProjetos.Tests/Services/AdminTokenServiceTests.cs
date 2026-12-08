using ApiProjetos.Services.Auth;
using ApiProjetos.Tests.Support;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;

namespace ApiProjetos.Tests.Services
{
    public class AdminTokenServiceTests
    {
        private const string Key = "unit-test-signing-key-with-32-chars-min";

        private static AdminTokenService Create(ManualTimeProvider time, string? key = Key)
        {
            var settings = new Dictionary<string, string?>();
            if (key != null) settings["AdminAuth:TokenSigningKey"] = key;
            var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
            return new AdminTokenService(config, time);
        }

        [Fact]
        public void Issue_Always_ReturnsBearerTokenValidForOneHour()
        {
            var service = Create(new ManualTimeProvider());

            var result = service.Issue("admin");

            Assert.Equal(3600, result.ExpiresIn);
            Assert.Equal("Bearer", result.TokenType);
            Assert.True(service.Validate(result.AccessToken));
        }

        [Fact]
        public void Validate_JustBeforeOneHour_StillAccepts()
        {
            var time = new ManualTimeProvider();
            var service = Create(time);
            var token = service.Issue("admin").AccessToken;

            time.Advance(TimeSpan.FromSeconds(3599));

            Assert.True(service.Validate(token));
        }

        [Fact]
        public void Validate_AtOneHour_Rejects()
        {
            var time = new ManualTimeProvider();
            var service = Create(time);
            var token = service.Issue("admin").AccessToken;

            time.Advance(TimeSpan.FromHours(1));

            Assert.False(service.Validate(token));
        }

        [Fact]
        public void Validate_TamperedPayload_Rejects()
        {
            var service = Create(new ManualTimeProvider());
            var parts = service.Issue("admin").AccessToken.Split('.');
            var forgedPayload = WebEncoders.Base64UrlEncode(
                System.Text.Encoding.UTF8.GetBytes("{\"Sub\":\"admin\",\"Iat\":0,\"Exp\":99999999999}"));

            Assert.False(service.Validate($"{forgedPayload}.{parts[1]}"));
        }

        [Fact]
        public void Validate_TamperedSignature_Rejects()
        {
            var service = Create(new ManualTimeProvider());
            var token = service.Issue("admin").AccessToken;
            var last = token[^1] == 'A' ? 'B' : 'A';

            Assert.False(service.Validate(token[..^1] + last));
        }

        [Fact]
        public void Validate_TokenSignedWithAnotherKey_Rejects()
        {
            var time = new ManualTimeProvider();
            var foreign = Create(time, "another-signing-key-with-32-chars-min!").Issue("admin").AccessToken;

            Assert.False(Create(time).Validate(foreign));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("garbage")]
        [InlineData("a.b.c")]
        [InlineData("!!!.???")]
        public void Validate_MalformedToken_RejectsWithoutThrowing(string? token)
        {
            Assert.False(Create(new ManualTimeProvider()).Validate(token));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("too-short")]
        public void IsConfigured_MissingOrShortKey_IsFalseAndNothingValidates(string? key)
        {
            var time = new ManualTimeProvider();
            var token = Create(time).Issue("admin").AccessToken;
            var service = Create(time, key);

            Assert.False(service.IsConfigured);
            Assert.False(service.Validate(token));
            Assert.Throws<InvalidOperationException>(() => service.Issue("admin"));
        }
    }
}
