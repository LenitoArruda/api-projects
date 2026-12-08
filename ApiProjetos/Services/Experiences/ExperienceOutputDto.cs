using ApiProjetos.Domains.Entities;
using ApiProjetos.Services.Skills;
using Swashbuckle.AspNetCore.Annotations;

namespace ApiProjetos.Services.Experiences
{
    public class ExperienceActivityOutputDto
    {
        public string Description { get; set; }
        public string DescriptionBr { get; set; }

        public ExperienceActivityOutputDto(ExperienceActivity activity)
        {
            Description = activity.Description;
            DescriptionBr = activity.DescriptionBr;
        }
    }

    public class ExperienceOutputDto
    {
        public int Id { get; set; }
        public string Company { get; set; }
        public string? CompanyBr { get; set; }
        public string Role { get; set; }
        public string RoleBr { get; set; }
        public string? Location { get; set; }
        public string? LocationBr { get; set; }

        [SwaggerSchema("Início (AAAA-MM-DD, dia sempre 01).", Format = "date")]
        public DateOnly StartDate { get; set; }

        [SwaggerSchema("Fim (AAAA-MM-DD, dia sempre 01). null = cargo atual.", Format = "date")]
        public DateOnly? EndDate { get; set; }

        [SwaggerSchema("O que foi feito, na ordem cadastrada. Lista vazia quando não há atividades.")]
        public List<ExperienceActivityOutputDto> Activities { get; set; }

        [SwaggerSchema("Skills da experiência, na ordem cadastrada, no mesmo formato de Project.skills.")]
        public List<SkillOutputDto> Skills { get; set; }

        public ExperienceOutputDto(Experience experience)
        {
            Id = experience.Id;
            Company = experience.Company;
            CompanyBr = experience.CompanyBr;
            Role = experience.Role;
            RoleBr = experience.RoleBr;
            Location = experience.Location;
            LocationBr = experience.LocationBr;
            StartDate = experience.StartDate;
            EndDate = experience.EndDate;
            Activities = experience.Activities
                .OrderBy(a => a.Position)
                .Select(a => new ExperienceActivityOutputDto(a))
                .ToList();
            Skills = experience.ExperienceSkills
                .OrderBy(es => es.Position)
                .Select(es => new SkillOutputDto(es.Skill))
                .ToList();
        }
    }
}
