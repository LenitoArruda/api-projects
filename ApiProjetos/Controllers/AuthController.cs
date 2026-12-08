using ApiProjetos.Services.Auth;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace ApiProjetos.Controllers
{
    [ApiController]
    [Route("auth")]
    public class AuthController : ControllerBase
    {
        private readonly AuthService _authService;

        public AuthController(AuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("login")]
        [SwaggerOperation(
            Summary = "POST login",
            Description = "Login do administrador. Devolve token Bearer válido por 1 hora (sem renovação). " +
                "Até 10 tentativas por 15 minutos por origem; acima disso, 429. Também exige os headers HMAC.")]
        [SwaggerResponse(StatusCodes.Status200OK, "Token emitido; corpo { \"accessToken\", \"tokenType\": \"Bearer\", \"expiresIn\": segundos }", typeof(LoginOutputDto))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "Credenciais inválidas; corpo { \"message\": \"…\" }")]
        [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Excesso de tentativas; header Retry-After em segundos")]
        public async Task<IActionResult> Login([FromBody] LoginInputDto input)
        {
            var origin = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var result = await _authService.Login(input, origin);

            switch (result.Status)
            {
                case LoginStatus.Success:
                    return Ok(result.Token);
                case LoginStatus.TooManyAttempts:
                    Response.Headers.RetryAfter = result.RetryAfterSeconds.ToString();
                    return StatusCode(StatusCodes.Status429TooManyRequests, new { message = "Muitas tentativas de login. Tente novamente mais tarde." });
                default:
                    return Unauthorized(new { message = "Credenciais inválidas" });
            }
        }
    }
}
