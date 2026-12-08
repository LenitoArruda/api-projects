using System.Security.Cryptography;
using System.Text;
using ApiProjetos.Domains.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Services.Auth
{
    public class AuthService
    {
        public const int MaxAttempts = 10;
        public static readonly TimeSpan AttemptWindow = TimeSpan.FromMinutes(15);
        public const string UsernameConfig = "AdminAuth:Username";
        public const string PasswordConfig = "AdminAuth:Password";

        private readonly PostgreDBSettings _context;
        private readonly IConfiguration _config;
        private readonly AdminTokenService _tokens;
        private readonly TimeProvider _time;
        private readonly ILogger<AuthService> _logger;

        public AuthService(
            PostgreDBSettings context,
            IConfiguration config,
            AdminTokenService tokens,
            TimeProvider time,
            ILogger<AuthService> logger)
        {
            _context = context;
            _config = config;
            _tokens = tokens;
            _time = time;
            _logger = logger;
        }

        public async Task<LoginResult> Login(LoginInputDto? input, string origin)
        {
            var now = _time.GetUtcNow();
            var originHash = Hash(origin);
            var windowStart = now - AttemptWindow;

            await PruneExpiredAttempts(windowStart);

            // Insere antes de contar: requisições concorrentes nunca furam o limite.
            var attempt = new LoginAttempt { OriginHash = originHash, AttemptedAt = now };
            _context.LoginAttempts.Add(attempt);
            await _context.SaveChangesAsync();

            var recent = await _context.LoginAttempts
                .Where(a => a.OriginHash == originHash && a.AttemptedAt > windowStart)
                .Select(a => a.AttemptedAt)
                .ToListAsync();

            if (recent.Count > MaxAttempts)
            {
                // Tentativa bloqueada não prorroga a janela.
                _context.LoginAttempts.Remove(attempt);
                await _context.SaveChangesAsync();

                var retryAfter = (int)Math.Ceiling((recent.Min() + AttemptWindow - now).TotalSeconds);
                _logger.LogWarning("Login bloqueado por excesso de tentativas (origem {Origin}).", originHash[..8]);
                return LoginResult.TooManyAttempts(Math.Max(retryAfter, 1));
            }

            if (!CredentialsMatch(input))
            {
                _logger.LogWarning("Falha de login do administrador (origem {Origin}).", originHash[..8]);
                return LoginResult.InvalidCredentials();
            }

            var token = _tokens.Issue("admin");
            _logger.LogInformation("Login do administrador aceito (origem {Origin}).", originHash[..8]);
            return LoginResult.Success(token);
        }

        // Poda em transacao propria: outra instancia pode apagar as mesmas linhas ao mesmo tempo
        // (DbUpdateConcurrencyException), o que nao pode derrubar o login nem a gravacao da tentativa.
        private async Task PruneExpiredAttempts(DateTimeOffset windowStart)
        {
            var expired = await _context.LoginAttempts.Where(a => a.AttemptedAt <= windowStart).ToListAsync();
            if (expired.Count == 0) return;

            _context.LoginAttempts.RemoveRange(expired);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                // Outra instancia ja apagou: e o estado desejado.
            }
            finally
            {
                _context.ChangeTracker.Clear();
            }
        }

        private bool CredentialsMatch(LoginInputDto? input)
        {
            var username = _config[UsernameConfig];
            var password = _config[PasswordConfig];

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password) || !_tokens.IsConfigured)
            {
                _logger.LogWarning("Credenciais do administrador ou chave do token não configuradas: login recusado.");
                return false;
            }

            // Os dois campos são sempre comparados, sem curto-circuito.
            var usernameMatches = ConstantTimeEquals(input?.Username ?? string.Empty, username);
            var passwordMatches = ConstantTimeEquals(input?.Password ?? string.Empty, password);
            return usernameMatches & passwordMatches;
        }

        private static bool ConstantTimeEquals(string received, string expected) =>
            CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(received)),
                SHA256.HashData(Encoding.UTF8.GetBytes(expected)));

        private static string Hash(string origin) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(origin)));
    }
}
