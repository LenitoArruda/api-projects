using ApiProjetos.Domains.Entities;
using Swashbuckle.AspNetCore.Annotations;

namespace ApiProjetos.Services.Skills
{
    public class SkillWithProjectsOutputDto : SkillOutputDto
    {
        [SwaggerSchema("O que o dono sabe fazer com a skill, em inglês, na ordem cadastrada. Lista vazia quando não cadastrado.")]
        public List<string> Capabilities { get; set; }

        [SwaggerSchema("O que o dono sabe fazer com a skill, em português, na ordem cadastrada. Lista vazia quando não cadastrado.")]
        public List<string> CapabilitiesBr { get; set; }

        [SwaggerSchema("Projetos em que a skill foi aplicada, ordenados por id, com o uso da skill em cada um (sem as skills de cada projeto).")]
        public List<SkillProjectOutputDto> Projects { get; set; }

        public SkillWithProjectsOutputDto(Skill skill) : base(skill)
        {
            Capabilities = skill.Capabilities.ToList();
            CapabilitiesBr = skill.CapabilitiesBr.ToList();
            Projects = skill.ProjectSkills
                .OrderBy(link => link.ProjectId)
                .Select(link => new SkillProjectOutputDto(link))
                .ToList();
        }
    }
}
