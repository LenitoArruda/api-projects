using ApiProjetos.Domains.Entities;

namespace ApiProjetos.Services.Skills
{
    public class SkillOutputDto
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? DescriptionBr { get; set; }
        public int Stars { get; set; }
        public int YearsExperience { get; set; }
        public string? UrlImg { get; set; }

        public SkillOutputDto(Skill skill) { 
            Id = skill.Id;
            Name = skill.Name;
            Description = skill.Description;
            DescriptionBr = skill.DescriptionBr;
            Stars = skill.Stars;
            YearsExperience = skill.YearsExperience;
            UrlImg = skill.UrlImg;
        }
    }
}
