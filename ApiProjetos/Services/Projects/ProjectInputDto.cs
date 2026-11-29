using ApiProjetos.Domains.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Services.Projects
{
    public class ProjectInputDto
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? DescriptionBr { get; set; }
        public string? ShortDescription { get; set; }
        public string? ShortDescriptionBr { get; set; }
        public string? UrlWebsite { get; set; }
        public string? UrlGithub { get; set; }
        public string? UrlVideo { get; set; }

        public List<int>? SkillIds { get; set; }

        public async Task<Project> ToProject(PostgreDBSettings context)
        {
            var skills = SkillIds != null
                ? await context.Skills.Where(s => SkillIds.Contains(s.Id)).ToListAsync()
                : new List<Skill>();

            return new Project
            {
                Name = Name,
                Description = Description,
                DescriptionBr = DescriptionBr,
                ShortDescription = ShortDescription,
                ShortDescriptionBr = ShortDescriptionBr,
                UrlVideo = UrlVideo,
                UrlWebsite = UrlWebsite,
                UrlGithub = UrlGithub,
                Skills = skills
            };
        }

        public async Task<Project> Update(Project original, PostgreDBSettings context)
        {
            original.Name = Name;
            original.Description = Description;
            original.DescriptionBr = DescriptionBr;
            original.ShortDescription = ShortDescription;
            original.ShortDescriptionBr = ShortDescriptionBr;
            original.UrlVideo = UrlVideo;
            original.UrlWebsite = UrlWebsite;
            original.UrlGithub = UrlGithub;

            if (SkillIds != null)
            {
                original.Skills = await context.Skills.Where(s => SkillIds.Contains(s.Id)).ToListAsync();
            }

            return original;
        }
    }
}
