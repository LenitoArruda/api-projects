using ApiProjetos.Domains.Entities;
using ApiProjetos.Services.Skills;
using Swashbuckle.AspNetCore.Annotations;

namespace ApiProjetos.Services.Projects
{
    public class ProjectOutputDto
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? DescriptionBr { get; set; }
        public string? ShortDescription { get; set; }
        public string? ShortDescriptionBr { get; set; }
        public string? UrlWebsite { get; set; }
        public string? UrlVideo { get; set; }
        public string? UrlGithub { get; set; }

        [SwaggerSchema("Início do projeto (AAAA-MM-DD, dia sempre 01). null apenas em projetos antigos ainda não preenchidos.", Format = "date")]
        public DateOnly? StartDate { get; set; }

        [SwaggerSchema("Fim do projeto (AAAA-MM-DD, dia sempre 01). null = em andamento.", Format = "date")]
        public DateOnly? EndDate { get; set; }

        [SwaggerSchema("Uso de IA: none (sem IA), assisted (dono desenvolveu com IA apoiando) ou generated (gerado majoritariamente por IA, com direção e revisão do dono).")]
        public string AiUsage { get; set; }

        public List<SkillOutputDto> Skills { get; set; }

        public ProjectOutputDto(Project project)
        {
            Id = project.Id;
            Name = project.Name;
            Description = project.Description;
            DescriptionBr = project.DescriptionBr;
            ShortDescription = project.ShortDescription;
            ShortDescriptionBr = project.ShortDescriptionBr;
            UrlWebsite = project.UrlWebsite;
            UrlVideo = project.UrlVideo;
            UrlGithub = project.UrlGithub;
            StartDate = project.StartDate;
            EndDate = project.EndDate;
            AiUsage = project.AiUsage;
            Skills = project.Skills?.Select(s => new SkillOutputDto(s)).ToList() ?? new();
        }
    }
}
