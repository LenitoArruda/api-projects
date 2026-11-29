using System.ComponentModel.DataAnnotations.Schema;

namespace ApiProjetos.Domains.Entities
{
    [Table("Projects")]
    public class Project
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? DescriptionBr { get; set; }
        public string? ShortDescription { get; set; }
        public string? ShortDescriptionBr { get; set; }
        public string? UrlVideo { get; set; }
        public string? UrlWebsite { get; set; }
        public string? UrlGithub { get; set; }
        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public string AiUsage { get; set; } = "none";
        public ICollection<Skill>? Skills { get; set; }

    }
}
