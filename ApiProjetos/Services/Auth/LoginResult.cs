namespace ApiProjetos.Services.Auth
{
    public enum LoginStatus
    {
        Success,
        InvalidCredentials,
        TooManyAttempts
    }

    public sealed class LoginResult
    {
        private LoginResult(LoginStatus status, LoginOutputDto? token, int retryAfterSeconds)
        {
            Status = status;
            Token = token;
            RetryAfterSeconds = retryAfterSeconds;
        }

        public LoginStatus Status { get; }
        public LoginOutputDto? Token { get; }
        public int RetryAfterSeconds { get; }

        public static LoginResult Success(LoginOutputDto token) => new(LoginStatus.Success, token, 0);
        public static LoginResult InvalidCredentials() => new(LoginStatus.InvalidCredentials, null, 0);
        public static LoginResult TooManyAttempts(int retryAfterSeconds) => new(LoginStatus.TooManyAttempts, null, retryAfterSeconds);
    }
}
