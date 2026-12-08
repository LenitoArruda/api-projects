using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ApiProjetos.Domains.Entities
{
    [Table("LoginAttempts")]
    public class LoginAttempt
    {
        public int Id { get; set; }

        [MaxLength(64)]
        public string OriginHash { get; set; } = string.Empty;

        public DateTimeOffset AttemptedAt { get; set; }
    }
}
