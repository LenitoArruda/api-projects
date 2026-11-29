using ApiProjetos.Domains.Entities;
using ApiProjetos.Services.Skills;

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
            Skills = project.Skills?.Select(s => new SkillOutputDto(s)).ToList() ?? new();
        }
    }
}
