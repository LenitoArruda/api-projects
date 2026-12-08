using System.ComponentModel.DataAnnotations.Schema;

namespace ApiProjetos.Domains.Entities
{
    [Table("ExperienceActivities")]
    public class ExperienceActivity
    {
        public int Id { get; set; }
        public int ExperienceId { get; set; }
        public int Position { get; set; }
        public string Description { get; set; } = string.Empty;
        public string DescriptionBr { get; set; } = string.Empty;
        public Experience Experience { get; set; } = null!;
    }
}
