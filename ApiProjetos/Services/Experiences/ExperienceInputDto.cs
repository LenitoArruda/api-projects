using Swashbuckle.AspNetCore.Annotations;

namespace ApiProjetos.Services.Experiences
{
    [SwaggerSchema(Required = new[] { "company", "role", "roleBr", "startDate" })]
    public class ExperienceInputDto
    {
        [SwaggerSchema("Empresa (inglês). Obrigatório; até 150 caracteres.")]
        public string? Company { get; set; }

        [SwaggerSchema("Empresa (português). Opcional; null = o nome é o mesmo nos dois idiomas. Até 150 caracteres.")]
        public string? CompanyBr { get; set; }

        [SwaggerSchema("Cargo (inglês). Obrigatório; até 150 caracteres.")]
        public string? Role { get; set; }

        [SwaggerSchema("Cargo (português). Obrigatório; até 150 caracteres.")]
        public string? RoleBr { get; set; }

        [SwaggerSchema("Local ou modalidade (inglês). Opcional; até 150 caracteres.")]
        public string? Location { get; set; }

        [SwaggerSchema("Local ou modalidade (português). Opcional; até 150 caracteres.")]
        public string? LocationBr { get; set; }

        [SwaggerSchema("Início (AAAA-MM-DD). Obrigatório; precisão de mês: o dia é gravado como 01. Não pode ser posterior ao mês atual.", Format = "date")]
        public string? StartDate { get; set; }

        [SwaggerSchema("Fim (AAAA-MM-DD). Opcional: null = cargo atual. O dia é gravado como 01; não pode ser anterior a startDate nem posterior ao mês atual.", Format = "date")]
        public string? EndDate { get; set; }

        [SwaggerSchema("Atividades, na ordem de exibição (até 15). Ausente ou null: no POST = nenhuma; no PUT = mantém as gravadas. [] remove todas.")]
        public List<ExperienceActivityInputDto?>? Activities { get; set; }

        [SwaggerSchema("Ids das skills, na ordem de exibição. Ids inexistentes são ignorados; repetidos valem uma vez. Ausente ou null: no POST = nenhuma; no PUT = mantém as gravadas. [] remove todas.")]
        public List<int>? SkillIds { get; set; }
    }
}
