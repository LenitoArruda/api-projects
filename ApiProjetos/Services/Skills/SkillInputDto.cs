using ApiProjetos.Domains.Entities;

namespace ApiProjetos.Services.Skills
{
    public class SkillInputDto
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? DescriptionBr { get; set; }
        public int Stars { get; set; }
        public int YearsExperience { get; set; }
        public string? UrlImg { get; set; }

        public Skill ToSkill()
        {
            return new Skill
            {
                Name = Name,
                Description = Description,
                DescriptionBr = DescriptionBr,
                Stars = Stars,
                YearsExperience = YearsExperience,
                UrlImg = UrlImg
            };
        }

        public Skill Update(Skill skillOriginal)
        {
            skillOriginal.Name = Name;
            skillOriginal.Description = Description;
            skillOriginal.DescriptionBr = DescriptionBr;
            skillOriginal.Stars = Stars;
            skillOriginal.YearsExperience = YearsExperience;
            skillOriginal.UrlImg = UrlImg;

            return skillOriginal;
        }
    }
}
