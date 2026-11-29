using System.ComponentModel.DataAnnotations.Schema;

namespace ApiProjetos.Domains.Entities
{
    [Table("Skills")]
    public class Skill
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? DescriptionBr { get; set; }
        public int Stars { get; set; }
        public int YearsExperience { get; set; }
        public string? UrlImg { get; set; }
        public ICollection<Project>? Projects { get; set; }
    }
}
