using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Libero.Shared.Models
{
    [Table("Users")]
    public class User
    {
        [Key]
        public int Id { get; set; }
        public Libero.Shared.DTOs.Capability Rights { get; set; } = Libero.Shared.DTOs.Capability.Legacy;

        [Required]
        public int RoleId { get; set; }

        [ForeignKey(nameof(RoleId))]
        public virtual Role Role { get; set; } = null!;

        [Required]
        [MaxLength(50)]
        public string Username { get; set; } = string.Empty;

        [Required]
        [MaxLength(255)]
        [ConcurrencyCheck]
        public string PasswordHash { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string FullName { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? Phone { get; set; }

        [MaxLength(255)]
        [ConcurrencyCheck]
        public string? Email { get; set; }

        [MaxLength(255), ConcurrencyCheck]
        public string? VerifiedEmail { get; set; }

        [MaxLength(30)]
        public string? IdentityCard { get; set; }

        [MaxLength(255)]
        public string? Address { get; set; }

        [ConcurrencyCheck]
        public Guid AccessVersion { get; set; } = Guid.NewGuid();

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public virtual Cart? Cart { get; set; }
        public virtual ICollection<Notification> Notifications { get; set; } = new List<Notification>();
    }
}