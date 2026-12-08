namespace ApiProjetos.Services.Auth
{
    public class LoginOutputDto
    {
        public LoginOutputDto(string accessToken, int expiresIn)
        {
            AccessToken = accessToken;
            ExpiresIn = expiresIn;
        }

        public string AccessToken { get; }
        public string TokenType => "Bearer";
        public int ExpiresIn { get; }
    }
}
