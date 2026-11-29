using ApiProjetos.Domains.Entities;
using Swashbuckle.AspNetCore.Annotations;

namespace ApiProjetos.Services.Skills
{
    public class SkillProjectOutputDto
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? ShortDescription { get; set; }
        public string? ShortDescriptionBr { get; set; }

        [SwaggerSchema("Início do projeto (AAAA-MM-DD, dia sempre 01) ou null.", Format = "date")]
        public DateOnly? StartDate { get; set; }

        [SwaggerSchema("Fim do projeto (AAAA-MM-DD, dia sempre 01). null = em andamento.", Format = "date")]
        public DateOnly? EndDate { get; set; }

        [SwaggerSchema("Uso de IA no projeto: none, assisted ou generated.")]
        public string AiUsage { get; set; }

        [SwaggerSchema("Papel da skill neste projeto, em inglês. null quando não cadastrado.")]
        public string? Usage { get; set; }

        [SwaggerSchema("Papel da skill neste projeto, em português. null quando não cadastrado.")]
        public string? UsageBr { get; set; }

        public SkillProjectOutputDto(ProjectSkill link)
        {
            Id = link.Project.Id;
            Name = link.Project.Name;
            ShortDescription = link.Project.ShortDescription;
            ShortDescriptionBr = link.Project.ShortDescriptionBr;
            StartDate = link.Project.StartDate;
            EndDate = link.Project.EndDate;
            AiUsage = link.Project.AiUsage;
            Usage = link.Usage;
            UsageBr = link.UsageBr;
        }
    }
}
