using System.ComponentModel.DataAnnotations.Schema;

namespace ApiProjetos.Domains.Entities
{
    [Table("ExperienceSkills")]
    public class ExperienceSkill
    {
        public int ExperienceId { get; set; }
        public int SkillId { get; set; }
        public int Position { get; set; }
        public Experience Experience { get; set; } = null!;
        public Skill Skill { get; set; } = null!;
    }
}
