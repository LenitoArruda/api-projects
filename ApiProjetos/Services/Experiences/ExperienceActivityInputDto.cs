using Swashbuckle.AspNetCore.Annotations;

namespace ApiProjetos.Services.Experiences
{
    public class ExperienceActivityInputDto
    {
        [SwaggerSchema("O que foi feito, em inglês. Obrigatório; até 500 caracteres.")]
        public string? Description { get; set; }

        [SwaggerSchema("O que foi feito, em português. Obrigatório; até 500 caracteres.")]
        public string? DescriptionBr { get; set; }
    }
}
