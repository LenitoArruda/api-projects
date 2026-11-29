using Swashbuckle.AspNetCore.Annotations;

namespace ApiProjetos.Services.Projects
{
    public class ProjectSkillUsageInputDto
    {
        [SwaggerSchema("Papel da skill no projeto, em inglês. Até 500 caracteres; vazio, null ou ausente apaga o uso em inglês.")]
        public string? Usage { get; set; }

        [SwaggerSchema("Papel da skill no projeto, em português. Até 500 caracteres; vazio, null ou ausente apaga o uso em português.")]
        public string? UsageBr { get; set; }
    }
}
