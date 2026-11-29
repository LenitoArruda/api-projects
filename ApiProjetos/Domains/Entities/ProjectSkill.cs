using System.ComponentModel.DataAnnotations.Schema;

namespace ApiProjetos.Domains.Entities
{
    [Table("ProjectSkill")]
    public class ProjectSkill
    {
        public int ProjectId { get; set; }
        public int SkillId { get; set; }
        public string? Usage { get; set; }
        public string? UsageBr { get; set; }
        public Project Project { get; set; } = null!;
        public Skill Skill { get; set; } = null!;
    }
}
