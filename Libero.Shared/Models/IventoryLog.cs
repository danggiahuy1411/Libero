using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Libero.Shared.Models
{
    [Table("InventoryLogs")]
    public class InventoryLog
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int BookID { get; set; }

        [ForeignKey(nameof(BookID))]
        public virtual Book Book { get; set; } = null!;

        [Required]
        public  int staffID { get; set; }

        [ForeignKey(nameof(staffID))]
        public virtual User Staff { get; set; } = null!;

        [Required]
        public int ChangeQuantity { get; set; }

        [MaxLength(255)]
        public string? Reason { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}