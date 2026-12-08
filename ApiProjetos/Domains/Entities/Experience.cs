using System.ComponentModel.DataAnnotations.Schema;

namespace ApiProjetos.Domains.Entities
{
    [Table("Experiences")]
    public class Experience
    {
        public int Id { get; set; }
        public string Company { get; set; } = string.Empty;
        public string? CompanyBr { get; set; }
        public string Role { get; set; } = string.Empty;
        public string RoleBr { get; set; } = string.Empty;
        public string? Location { get; set; }
        public string? LocationBr { get; set; }
        public DateOnly StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public List<ExperienceActivity> Activities { get; set; } = new();
        public List<ExperienceSkill> ExperienceSkills { get; set; } = new();
    }
}
