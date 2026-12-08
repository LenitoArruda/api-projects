using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace ApiProjetos.Services.Auth
{
    /// <summary>
    /// Emite e valida o token do administrador: base64url(payload JSON).base64url(HMAC-SHA256).
    /// Expirado, adulterado e malformado são indistinguíveis para quem chama.
    /// </summary>
    public class AdminTokenService
    {
        public const int LifetimeSeconds = 3600;
        public const string SigningKeyConfig = "AdminAuth:TokenSigningKey";
        public const int MinimumSigningKeyLength = 32;

        private readonly IConfiguration _config;
        private readonly TimeProvider _time;

        public AdminTokenService(IConfiguration config, TimeProvider time)
        {
            _config = config;
            _time = time;
        }

        public bool IsConfigured => SigningKey() != null;

        public LoginOutputDto Issue(string subject)
        {
            var key = SigningKey() ?? throw new InvalidOperationException("Chave de assinatura do token não configurada.");
            var issuedAt = _time.GetUtcNow().ToUnixTimeSeconds();
            var payload = JsonSerializer.SerializeToUtf8Bytes(new TokenPayload(subject, issuedAt, issuedAt + LifetimeSeconds));
            var encodedPayload = WebEncoders.Base64UrlEncode(payload);
            return new LoginOutputDto($"{encodedPayload}.{Sign(encodedPayload, key)}", LifetimeSeconds);
        }

        public bool Validate(string? token)
        {
            var key = SigningKey();
            if (key == null || string.IsNullOrEmpty(token)) return false;

            var parts = token.Split('.');
            if (parts.Length != 2) return false;

            var expected = Encoding.ASCII.GetBytes(Sign(parts[0], key));
            var received = Encoding.UTF8.GetBytes(parts[1]);
            if (!CryptographicOperations.FixedTimeEquals(expected, received)) return false;

            try
            {
                var payload = JsonSerializer.Deserialize<TokenPayload>(WebEncoders.Base64UrlDecode(parts[0]));
                return payload != null && _time.GetUtcNow().ToUnixTimeSeconds() < payload.Exp;
            }
            catch (Exception ex) when (ex is JsonException or FormatException)
            {
                return false;
            }
        }

        private string? SigningKey()
        {
            var key = _config[SigningKeyConfig];
            return key is { Length: >= MinimumSigningKeyLength } ? key : null;
        }

        private static string Sign(string encodedPayload, string key)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
            return WebEncoders.Base64UrlEncode(hmac.ComputeHash(Encoding.UTF8.GetBytes(encodedPayload)));
        }

        private sealed record TokenPayload(string Sub, long Iat, long Exp);
    }
}
