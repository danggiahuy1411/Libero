using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Libero.Shared.Models
{
    [Table("OrderDetails")]
    public class OrderDetail
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int OrderId { get; set; }

        [ForeignKey(nameof(OrderId))]
        public virtual Order Order { get; set; } = null!;

        [Required]
        public int BookId { get; set; }

        [ForeignKey(nameof(BookId))]
        public virtual Book Book { get; set; } = null!;

        [Required]
        public int Quantity { get; set; }

        [Required]
        [MaxLength(200)]
        public string BookTitle { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18, 2)")]
        public decimal? UnitCost { get; set; }
        public decimal AllocatedDiscount { get; set; }
        public int Requested { get; set; }
        public decimal RefundShare { get; set; }
        public decimal? ReplacementCost { get; set; }
        public decimal UnitPrice { get; set; }
    }
}