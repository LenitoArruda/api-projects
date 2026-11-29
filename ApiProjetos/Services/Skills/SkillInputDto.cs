using ApiProjetos.Domains.Entities;
using Swashbuckle.AspNetCore.Annotations;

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

        [SwaggerSchema("O que o dono sabe fazer com a skill, em inglês. Opcional (ausente = lista vazia); até 15 itens, cada um não vazio e com até 150 caracteres; a ordem é preservada.")]
        public List<string>? Capabilities { get; set; }

        [SwaggerSchema("O que o dono sabe fazer com a skill, em português. Mesmas regras de capabilities.")]
        public List<string>? CapabilitiesBr { get; set; }

        public Skill ToSkill(List<string> capabilities, List<string> capabilitiesBr)
        {
            return new Skill
            {
                Name = Name,
                Description = Description,
                DescriptionBr = DescriptionBr,
                Stars = Stars,
                YearsExperience = YearsExperience,
                UrlImg = UrlImg,
                Capabilities = capabilities,
                CapabilitiesBr = capabilitiesBr
            };
        }

        public Skill Update(Skill skillOriginal, List<string> capabilities, List<string> capabilitiesBr)
        {
            skillOriginal.Name = Name;
            skillOriginal.Description = Description;
            skillOriginal.DescriptionBr = DescriptionBr;
            skillOriginal.Stars = Stars;
            skillOriginal.YearsExperience = YearsExperience;
            skillOriginal.UrlImg = UrlImg;
            skillOriginal.Capabilities = capabilities;
            skillOriginal.CapabilitiesBr = capabilitiesBr;

            return skillOriginal;
        }
    }
}
